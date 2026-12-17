import { DOCUMENT } from '@angular/common';
import { Injectable, OnDestroy, computed, inject, signal } from '@angular/core';
import { firstValueFrom, forkJoin } from 'rxjs';
import { HealthApiService } from '../../core/api/health-api.service';
import { ScratchItemsApiService } from '../../core/api/scratch-items-api.service';
import {
  ApiError,
  CreateScratchItemRequest,
  HealthStatusDto,
  ItemPriority,
  ItemStatus,
  STATUS_META,
  ScratchItemCountsDto,
  ScratchItemDto,
  ScratchItemFilterParams,
  ScratchItemSort,
  UpdateScratchItemRequest
} from '../../core/models/scratch-item.models';
import { AnnouncerService } from '../../core/services/announcer.service';

export type EditorMode = 'edit' | 'create';
export type MobileView = 'board' | 'editor';
export type ThemeMode = 'light' | 'dark';

const EMPTY_COUNTS: ScratchItemCountsDto = {
  total: 0,
  open: 0,
  inProgress: 0,
  done: 0,
  highPriorityOpen: 0
};

@Injectable()
export class BoardStateService implements OnDestroy {
  private readonly itemsApi = inject(ScratchItemsApiService);
  private readonly healthApi = inject(HealthApiService);
  private readonly announcer = inject(AnnouncerService);
  private readonly doc = inject(DOCUMENT);

  // Core server-backed state
  readonly items = signal<ScratchItemDto[]>([]);
  readonly totalCount = signal(0);
  readonly counts = signal<ScratchItemCountsDto>(EMPTY_COUNTS);
  readonly categories = signal<string[]>([]);
  readonly health = signal<HealthStatusDto | null>(null);
  readonly healthError = signal(false);

  // UI & interaction state
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly seeding = signal(false);
  readonly error = signal<ApiError | null>(null);
  readonly selectedId = signal<string | null>(null);
  readonly mode = signal<EditorMode>('edit');
  readonly mobileView = signal<MobileView>('board');
  readonly theme = signal<ThemeMode>('light');
  readonly guideOpen = signal(false);
  readonly inspectorWidth = signal(420);
  readonly deleteTarget = signal<ScratchItemDto | null>(null);
  readonly editorSyncRevision = signal(0);

  // Filter & sort state
  readonly statusFilter = signal<ItemStatus | 'all'>('all');
  readonly priorityFilter = signal<ItemPriority | 'all'>('all');
  readonly categoryFilter = signal<string>('all');
  readonly searchQuery = signal('');
  readonly sortOrder = signal<ScratchItemSort>('updated_desc');

  // Derived selectors
  readonly selectedItem = computed(() => {
    const id = this.selectedId();
    if (!id) return null;
    return this.items().find((item) => item.id === id) ?? null;
  });

  readonly hasActiveFilters = computed(
    () =>
      this.statusFilter() !== 'all' ||
      this.priorityFilter() !== 'all' ||
      this.categoryFilter() !== 'all' ||
      this.searchQuery().trim().length > 0
  );

  readonly extraFilterCount = computed(
    () =>
      (this.priorityFilter() !== 'all' ? 1 : 0) +
      (this.categoryFilter() !== 'all' ? 1 : 0) +
      (this.sortOrder() !== 'updated_desc' ? 1 : 0)
  );

  readonly isDatabaseEmpty = computed(() => !this.loading() && this.counts().total === 0);
  readonly isFilteredEmpty = computed(
    () => !this.loading() && this.counts().total > 0 && this.items().length === 0
  );

  private searchDebounce: ReturnType<typeof setTimeout> | null = null;
  private loadSeq = 0;

  constructor() {
    this.initTheme();
  }

  ngOnDestroy(): void {
    if (this.searchDebounce) {
      clearTimeout(this.searchDebounce);
      this.searchDebounce = null;
    }
  }

  private initTheme(): void {
    try {
      const saved = localStorage.getItem('scratchboard.theme');
      const prefersDark =
        typeof window !== 'undefined' &&
        window.matchMedia?.('(prefers-color-scheme: dark)').matches;
      const initial: ThemeMode =
        saved === 'dark' || saved === 'light' ? saved : prefersDark ? 'dark' : 'light';
      this.applyTheme(initial);
    } catch {
      this.applyTheme('light');
    }
  }

  toggleTheme(): void {
    const next: ThemeMode = this.theme() === 'light' ? 'dark' : 'light';
    this.applyTheme(next);
    try {
      localStorage.setItem('scratchboard.theme', next);
    } catch {
      // Ignore storage failures in restricted contexts
    }
  }

  private applyTheme(mode: ThemeMode): void {
    this.theme.set(mode);
    this.doc.documentElement.dataset['theme'] = mode;
  }

  toggleGuide(): void {
    this.guideOpen.update((v) => !v);
  }

  closeGuide(): void {
    this.guideOpen.set(false);
  }

  setMobileView(view: MobileView): void {
    this.mobileView.set(view);
  }

  setInspectorWidth(width: number): void {
    const clamped = Math.max(320, Math.min(580, Math.round(width)));
    this.inspectorWidth.set(clamped);
  }

  async initialize(): Promise<void> {
    await Promise.all([this.loadItems(), this.refreshHealth(false)]);
  }

  private currentFilters(): ScratchItemFilterParams {
    return {
      status: this.statusFilter(),
      priority: this.priorityFilter(),
      category: this.categoryFilter(),
      q: this.searchQuery(),
      sort: this.sortOrder()
    };
  }

  async loadItems(preserveSelection = true): Promise<void> {
    const seq = ++this.loadSeq;
    this.loading.set(true);
    this.announcer.announceLoading(true);
    try {
      const res = await firstValueFrom(this.itemsApi.listItems(this.currentFilters()));
      if (seq !== this.loadSeq) {
        return;
      }
      this.items.set(res.items);
      this.totalCount.set(res.totalCount);
      this.counts.set(res.counts);
      this.categories.set(res.categories);
      this.error.set(null);

      if (this.mode() === 'edit') {
        const currentId = this.selectedId();
        const stillVisible = preserveSelection && currentId && res.items.some((i) => i.id === currentId);
        if (!stillVisible) {
          this.selectedId.set(res.items[0]?.id ?? null);
        }
      }
    } catch (err) {
      if (seq !== this.loadSeq) {
        return;
      }
      const apiErr = err as ApiError;
      this.error.set(apiErr);
      if (apiErr.isUnavailable) {
        this.healthError.set(true);
      }
    } finally {
      if (seq === this.loadSeq) {
        this.loading.set(false);
        this.announcer.announceLoading(false);
      }
    }
  }

  async refreshHealth(announceResult = true): Promise<void> {
    try {
      const status = await firstValueFrom(this.healthApi.checkHealth());
      this.health.set(status);
      const isHealthy = status.status.toLowerCase() === 'healthy';
      this.healthError.set(!isHealthy);
      if (announceResult) {
        const db = status.checks?.['database'] ?? status.status;
        this.announcer.showToast(`GET /health -> 200 ${status.status} (SQLite: ${db})`);
      }
    } catch (err) {
      const apiErr = err as ApiError;
      this.healthError.set(true);
      if (announceResult) {
        this.error.set(apiErr);
        this.announcer.showToast(`Health check failed (${apiErr.status || 'network'})`);
      }
    }
  }

  setStatusFilter(status: ItemStatus | 'all'): void {
    this.statusFilter.set(status);
    void this.loadItems();
  }

  setPriorityFilter(priority: ItemPriority | 'all'): void {
    this.priorityFilter.set(priority);
    void this.loadItems();
  }

  setCategoryFilter(category: string): void {
    this.categoryFilter.set(category);
    void this.loadItems();
  }

  setSortOrder(sort: ScratchItemSort): void {
    this.sortOrder.set(sort);
    void this.loadItems();
  }

  setSearchQuery(q: string): void {
    this.searchQuery.set(q);
    if (this.searchDebounce) {
      clearTimeout(this.searchDebounce);
    }
    this.searchDebounce = setTimeout(() => {
      this.searchDebounce = null;
      void this.loadItems();
    }, 180);
  }

  clearSearchImmediately(): void {
    if (this.searchDebounce) {
      clearTimeout(this.searchDebounce);
      this.searchDebounce = null;
    }
    this.searchQuery.set('');
    void this.loadItems();
  }

  clearAllFilters(): void {
    if (this.searchDebounce) {
      clearTimeout(this.searchDebounce);
      this.searchDebounce = null;
    }
    this.statusFilter.set('all');
    this.priorityFilter.set('all');
    this.categoryFilter.set('all');
    this.searchQuery.set('');
    this.sortOrder.set('updated_desc');
    void this.loadItems();
  }

  resetSheetFilters(): void {
    this.priorityFilter.set('all');
    this.categoryFilter.set('all');
    this.sortOrder.set('updated_desc');
    void this.loadItems();
  }

  startCreate(): void {
    this.mode.set('create');
    this.mobileView.set('editor');
  }

  cancelCreate(): void {
    this.mode.set('edit');
    if (!this.selectedId() && this.items().length > 0) {
      this.selectedId.set(this.items()[0].id);
    }
    this.mobileView.set('board');
  }

  selectItem(id: string): void {
    this.mode.set('edit');
    this.selectedId.set(id);
    this.mobileView.set('editor');
  }

  stepSelection(delta: 1 | -1): void {
    const list = this.items();
    if (!list.length) return;
    const currentIdx = list.findIndex((i) => i.id === this.selectedId());
    const nextIdx =
      currentIdx === -1
        ? 0
        : Math.max(0, Math.min(list.length - 1, currentIdx + delta));
    const next = list[nextIdx];
    if (next) {
      this.mode.set('edit');
      this.selectedId.set(next.id);
    }
  }

  async createItem(payload: CreateScratchItemRequest): Promise<ScratchItemDto | null> {
    this.saving.set(true);
    try {
      const created = await firstValueFrom(this.itemsApi.createItem(payload));
      this.error.set(null);
      this.healthError.set(false);
      this.mode.set('edit');
      this.selectedId.set(created.id);
      this.mobileView.set('board');
      await this.loadItems(true);
      this.announcer.announce(`Created item ${created.title}`);
      this.announcer.showToast(`Created "${created.title}"`);
      return created;
    } catch (err) {
      this.handleMutationError(err as ApiError);
      return null;
    } finally {
      this.saving.set(false);
    }
  }

  async updateItem(id: string, payload: UpdateScratchItemRequest): Promise<ScratchItemDto | null> {
    this.saving.set(true);
    try {
      const updated = await firstValueFrom(this.itemsApi.updateItem(id, payload));
      this.error.set(null);
      this.healthError.set(false);
      this.replaceLocalItem(updated);
      this.editorSyncRevision.update((n) => n + 1);
      await this.loadItems(true);
      this.announcer.announce(`Saved changes to ${updated.title}`);
      this.announcer.showToast(`Saved "${updated.title}" (v${updated.version})`);
      return updated;
    } catch (err) {
      this.handleMutationError(err as ApiError);
      return null;
    } finally {
      this.saving.set(false);
    }
  }

  async toggleItem(item: ScratchItemDto): Promise<void> {
    this.saving.set(true);
    try {
      const updated = await firstValueFrom(this.itemsApi.toggleItem(item.id, item.version));
      this.error.set(null);
      this.healthError.set(false);
      this.replaceLocalItem(updated);
      await this.loadItems(true);
      const msg = `${updated.title} marked ${STATUS_META[updated.status].label}.`;
      this.announcer.announce(msg);
      this.announcer.showToast(msg);
    } catch (err) {
      this.handleMutationError(err as ApiError);
    } finally {
      this.saving.set(false);
    }
  }

  async updateItemStatus(item: ScratchItemDto, status: ItemStatus): Promise<void> {
    if (item.status === status) return;
    this.saving.set(true);
    try {
      const updated = await firstValueFrom(this.itemsApi.updateStatus(item.id, status, item.version));
      this.error.set(null);
      this.healthError.set(false);
      this.replaceLocalItem(updated);
      await this.loadItems(true);
      const msg = `Status updated to ${STATUS_META[updated.status].label}`;
      this.announcer.announce(msg);
      this.announcer.showToast(msg);
    } catch (err) {
      this.handleMutationError(err as ApiError);
    } finally {
      this.saving.set(false);
    }
  }

  requestDelete(item: ScratchItemDto): void {
    this.deleteTarget.set(item);
  }

  clearDeleteRequest(): void {
    this.deleteTarget.set(null);
  }

  async confirmDelete(item: ScratchItemDto): Promise<void> {
    this.saving.set(true);
    try {
      await firstValueFrom(this.itemsApi.deleteItem(item.id));
      this.error.set(null);
      this.healthError.set(false);
      this.deleteTarget.set(null);
      if (this.selectedId() === item.id) {
        this.selectedId.set(null);
      }
      this.mobileView.set('board');
      await this.loadItems(true);
      this.announcer.announce(`Deleted ${item.title}`);
      this.announcer.showToast(`Deleted "${item.title}"`);
    } catch (err) {
      this.deleteTarget.set(null);
      this.handleMutationError(err as ApiError);
    } finally {
      this.saving.set(false);
    }
  }

  async reloadAfterConflictOrError(): Promise<void> {
    const currentId = this.selectedId();
    this.error.set(null);
    await this.loadItems(true);
    if (this.error()) {
      return;
    }
    if (currentId && this.mode() === 'edit') {
      try {
        const fresh = await firstValueFrom(this.itemsApi.getItem(currentId));
        this.replaceLocalItem(fresh);
        this.selectedId.set(fresh.id);
      } catch {
        // Item may have been deleted; loadItems already updated selection
      }
    }
    this.editorSyncRevision.update((n) => n + 1);
    await this.refreshHealth(false);
    this.announcer.showToast('Reloaded latest items from /api/items');
  }

  dismissError(): void {
    this.error.set(null);
  }

  async createStarterItems(): Promise<void> {
    this.seeding.set(true);
    const starters: CreateScratchItemRequest[] = [
      {
        title: 'Verify SQLite WAL durability across container restarts',
        description: 'Confirm named volume persists scratch_items across docker compose restart api.',
        status: 'in_progress',
        priority: 'high',
        category: 'Backend',
        tags: ['sqlite', 'wal', 'docker']
      },
      {
        title: 'Review Galaxy Z Fold 7 dual-segment layout',
        description: 'Check <640px cover switcher, 640-1020px hinge gutter, and >=1021px 3-column studio.',
        status: 'open',
        priority: 'medium',
        category: 'UX',
        tags: ['foldable', 'responsive', 'a11y']
      },
      {
        title: 'Document ScratchBoard API endpoints',
        description: 'Verify OpenAPI/Swagger and README examples match /api/items and /health.',
        status: 'done',
        priority: 'low',
        category: 'Architecture',
        tags: ['docs', 'idesign']
      }
    ];

    try {
      const created = await firstValueFrom(
        forkJoin(starters.map((payload) => this.itemsApi.createItem(payload)))
      );
      this.error.set(null);
      this.selectedId.set(created[0]?.id ?? null);
      this.mode.set('edit');
      await this.loadItems(true);
      this.announcer.announce(`Created ${created.length} starter items`);
      this.announcer.showToast(`Created ${created.length} starter items`);
    } catch (err) {
      this.handleMutationError(err as ApiError);
    } finally {
      this.seeding.set(false);
    }
  }

  private replaceLocalItem(updated: ScratchItemDto): void {
    this.items.update((list) => list.map((item) => (item.id === updated.id ? updated : item)));
  }

  private handleMutationError(apiErr: ApiError): void {
    this.error.set(apiErr);
    if (apiErr.isUnavailable) {
      this.healthError.set(true);
    }
    this.announcer.announce(apiErr.detail, true);
  }
}
