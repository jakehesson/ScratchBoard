import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, throwError } from 'rxjs';
import {
  CreateScratchItemRequest,
  ItemStatus,
  ScratchItemDto,
  ScratchItemFilterParams,
  ScratchItemListResponse,
  ToggleScratchItemRequest,
  UpdateScratchItemRequest,
  UpdateScratchItemStatusRequest,
  parseApiError
} from '../models/scratch-item.models';

@Injectable({ providedIn: 'root' })
export class ScratchItemsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/items';

  listItems(filters: ScratchItemFilterParams = {}): Observable<ScratchItemListResponse> {
    let params = new HttpParams();

    if (filters.status && filters.status !== 'all') {
      params = params.set('status', filters.status);
    }
    if (filters.priority && filters.priority !== 'all') {
      params = params.set('priority', filters.priority);
    }
    if (filters.category && filters.category !== 'all' && filters.category.trim()) {
      params = params.set('category', filters.category.trim());
    }
    if (filters.q && filters.q.trim()) {
      params = params.set('q', filters.q.trim());
    }
    if (filters.sort) {
      params = params.set('sort', filters.sort);
    }

    return this.http
      .get<ScratchItemListResponse>(this.baseUrl, { params })
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  getItem(id: string): Observable<ScratchItemDto> {
    return this.http
      .get<ScratchItemDto>(`${this.baseUrl}/${encodeURIComponent(id)}`)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  createItem(payload: CreateScratchItemRequest): Observable<ScratchItemDto> {
    return this.http
      .post<ScratchItemDto>(this.baseUrl, payload)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  updateItem(id: string, payload: UpdateScratchItemRequest): Observable<ScratchItemDto> {
    return this.http
      .put<ScratchItemDto>(`${this.baseUrl}/${encodeURIComponent(id)}`, payload)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  toggleItem(id: string, version?: number): Observable<ScratchItemDto> {
    const body: ToggleScratchItemRequest = version != null ? { version } : {};
    return this.http
      .patch<ScratchItemDto>(`${this.baseUrl}/${encodeURIComponent(id)}/toggle`, body)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  updateStatus(id: string, status: ItemStatus, version?: number): Observable<ScratchItemDto> {
    const body: UpdateScratchItemStatusRequest = {
      status,
      ...(version != null ? { version } : {})
    };
    return this.http
      .patch<ScratchItemDto>(`${this.baseUrl}/${encodeURIComponent(id)}/status`, body)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }

  deleteItem(id: string): Observable<void> {
    return this.http
      .delete<void>(`${this.baseUrl}/${encodeURIComponent(id)}`)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }
}
