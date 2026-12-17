import { HttpErrorResponse } from '@angular/common/http';

export type ItemStatus = 'open' | 'in_progress' | 'done';
export type ItemPriority = 'low' | 'medium' | 'high';
export type ScratchItemSort =
  | 'updated_desc'
  | 'created_desc'
  | 'priority_desc'
  | 'status_asc'
  | 'title_asc';

export interface ScratchItemDto {
  id: string;
  title: string;
  description: string | null;
  status: ItemStatus;
  isCompleted: boolean;
  priority: ItemPriority;
  category: string | null;
  tags: string[];
  version: number;
  createdAt: string;
  updatedAt: string;
  completedAt: string | null;
}

export interface ScratchItemCountsDto {
  total: number;
  open: number;
  inProgress: number;
  done: number;
  highPriorityOpen: number;
}

export interface ScratchItemListResponse {
  items: ScratchItemDto[];
  totalCount: number;
  counts: ScratchItemCountsDto;
  categories: string[];
}

export interface ScratchItemFilterParams {
  status?: ItemStatus | 'all';
  priority?: ItemPriority | 'all';
  category?: string;
  q?: string;
  sort?: ScratchItemSort;
}

export interface CreateScratchItemRequest {
  title: string;
  description?: string | null;
  status?: ItemStatus;
  priority?: ItemPriority;
  category?: string | null;
  tags?: string[];
}

export interface UpdateScratchItemRequest {
  title: string;
  description?: string | null;
  status: ItemStatus;
  priority: ItemPriority;
  category?: string | null;
  tags?: string[];
  version?: number | null;
}

export interface UpdateScratchItemStatusRequest {
  status: ItemStatus;
  version?: number | null;
}

export interface ToggleScratchItemRequest {
  version?: number | null;
}

export interface HealthStatusDto {
  status: 'Healthy' | 'Unhealthy' | string;
  checks: Record<string, string>;
  timestampUtc: string;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export interface ApiError {
  status: number;
  title: string;
  detail: string;
  traceId?: string;
  fieldErrors: Record<string, string[]>;
  isConflict: boolean;
  isNotFound: boolean;
  isValidation: boolean;
  isUnavailable: boolean;
  raw?: ProblemDetails;
}

export const STATUS_META: Record<ItemStatus, { label: string; icon: string }> = {
  open: { label: 'Open', icon: '○' },
  in_progress: { label: 'In Progress', icon: '◐' },
  done: { label: 'Done', icon: '✓' }
};

export const PRIORITY_META: Record<ItemPriority, { label: string; icon: string }> = {
  high: { label: 'High', icon: '▲▲' },
  medium: { label: 'Medium', icon: '●' },
  low: { label: 'Low', icon: '▼' }
};

export function parseApiError(err: unknown): ApiError {
  if (err instanceof HttpErrorResponse) {
    const status = err.status || 0;
    const body = err.error && typeof err.error === 'object' ? (err.error as Record<string, unknown>) : null;
    const problem = body as ProblemDetails | null;

    if (status === 0) {
      return {
        status: 0,
        title: 'Unable to reach ScratchBoard API',
        detail: 'Network error or API server is unreachable. Verify the backend container is running and retry.',
        fieldErrors: {},
        isConflict: false,
        isNotFound: false,
        isValidation: false,
        isUnavailable: true
      };
    }

    const fieldErrors: Record<string, string[]> = {};
    if (problem?.errors && typeof problem.errors === 'object') {
      for (const [key, messages] of Object.entries(problem.errors)) {
        if (Array.isArray(messages)) {
          fieldErrors[key.toLowerCase()] = messages.map(String);
        }
      }
    }

    const healthBody = body && 'checks' in body ? (body as unknown as HealthStatusDto) : null;
    const defaultTitles: Record<number, string> = {
      400: 'Validation error',
      404: 'Item not found',
      409: 'Concurrency conflict',
      503: 'Service unavailable',
      500: 'Server error'
    };

    const title =
      (typeof problem?.title === 'string' && problem.title.trim()) ||
      (healthBody ? `API ${healthBody.status || 'Unhealthy'}` : '') ||
      defaultTitles[status] ||
      `Request failed (HTTP ${status})`;

    const detail =
      (typeof problem?.detail === 'string' && problem.detail.trim()) ||
      (status === 409
        ? 'Another request modified this item before your save. Reload the latest version and try again.'
        : status === 503
          ? 'SQLite storage health check returned an unavailable response. Local draft edits were preserved.'
          : err.message || 'An unexpected API error occurred.');

    return {
      status,
      title,
      detail,
      traceId: typeof problem?.traceId === 'string' ? problem.traceId : undefined,
      fieldErrors,
      isConflict: status === 409,
      isNotFound: status === 404,
      isValidation: status === 400,
      isUnavailable: status === 503 || status >= 500 || status === 0,
      raw: problem ?? undefined
    };
  }

  return {
    status: 0,
    title: 'Unexpected error',
    detail: err instanceof Error ? err.message : 'An unknown error occurred.',
    fieldErrors: {},
    isConflict: false,
    isNotFound: false,
    isValidation: false,
    isUnavailable: true
  };
}
