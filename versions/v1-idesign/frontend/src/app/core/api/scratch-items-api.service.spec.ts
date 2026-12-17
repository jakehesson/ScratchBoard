import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiError, ScratchItemDto, ScratchItemListResponse } from '../models/scratch-item.models';
import { ScratchItemsApiService } from './scratch-items-api.service';

describe('ScratchItemsApiService', () => {
  let service: ScratchItemsApiService;
  let httpMock: HttpTestingController;

  const sampleItem: ScratchItemDto = {
    id: '4f2a9c10-7b11-4e92-a31c-100000000001',
    title: 'Verify SQLite WAL pragmas',
    description: 'Ensure busy_timeout=5000',
    status: 'open',
    isCompleted: false,
    priority: 'high',
    category: 'Backend',
    tags: ['sqlite', 'wal'],
    version: 1,
    createdAt: '2026-12-16T06:00:00.0000000Z',
    updatedAt: '2026-12-16T06:00:00.0000000Z',
    completedAt: null
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(ScratchItemsApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('calls relative /api/items with active filters and omits "all"', () => {
    const mockResponse: ScratchItemListResponse = {
      items: [sampleItem],
      totalCount: 1,
      counts: { total: 3, open: 1, inProgress: 1, done: 1, highPriorityOpen: 1 },
      categories: ['Backend']
    };

    let received: ScratchItemListResponse | undefined;
    service
      .listItems({
        status: 'open',
        priority: 'all',
        category: 'Backend',
        q: '  sqlite  ',
        sort: 'priority_desc'
      })
      .subscribe((res) => (received = res));

    const req = httpMock.expectOne(
      (r) =>
        r.url === '/api/items' &&
        r.params.get('status') === 'open' &&
        !r.params.has('priority') &&
        r.params.get('category') === 'Backend' &&
        r.params.get('q') === 'sqlite' &&
        r.params.get('sort') === 'priority_desc'
    );
    expect(req.request.method).toBe('GET');
    req.flush(mockResponse);
    expect(received).toEqual(mockResponse);
  });

  it('calls relative POST /api/items on createItem', () => {
    let created: ScratchItemDto | undefined;
    service
      .createItem({
        title: 'New note',
        priority: 'high',
        tags: ['api']
      })
      .subscribe((res) => (created = res));

    const req = httpMock.expectOne('/api/items');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      title: 'New note',
      priority: 'high',
      tags: ['api']
    });
    req.flush(sampleItem, { status: 201, statusText: 'Created' });
    expect(created).toEqual(sampleItem);
  });

  it('calls relative PUT /api/items/{id} with version on updateItem', () => {
    service
      .updateItem(sampleItem.id, {
        title: 'Updated title',
        description: null,
        status: 'in_progress',
        priority: 'high',
        category: 'Backend',
        tags: ['sqlite'],
        version: 2
      })
      .subscribe();

    const req = httpMock.expectOne(`/api/items/${sampleItem.id}`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.version).toBe(2);
    req.flush({ ...sampleItem, version: 3 });
  });

  it('calls relative PATCH /api/items/{id}/toggle with optional version', () => {
    service.toggleItem(sampleItem.id, 1).subscribe();
    const reqWithVersion = httpMock.expectOne(`/api/items/${sampleItem.id}/toggle`);
    expect(reqWithVersion.request.method).toBe('PATCH');
    expect(reqWithVersion.request.body).toEqual({ version: 1 });
    reqWithVersion.flush({ ...sampleItem, status: 'done', isCompleted: true, version: 2 });

    service.toggleItem(sampleItem.id).subscribe();
    const reqNoVersion = httpMock.expectOne(`/api/items/${sampleItem.id}/toggle`);
    expect(reqNoVersion.request.body).toEqual({});
    reqNoVersion.flush(sampleItem);
  });

  it('calls relative PATCH /api/items/{id}/status', () => {
    service.updateStatus(sampleItem.id, 'in_progress', 1).subscribe();
    const req = httpMock.expectOne(`/api/items/${sampleItem.id}/status`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ status: 'in_progress', version: 1 });
    req.flush({ ...sampleItem, status: 'in_progress', version: 2 });
  });

  it('calls relative DELETE /api/items/{id}', () => {
    let completed = false;
    service.deleteItem(sampleItem.id).subscribe(() => (completed = true));
    const req = httpMock.expectOne(`/api/items/${sampleItem.id}`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
    expect(completed).toBeTrue();
  });

  it('maps 400 ValidationProblemDetails into typed ApiError fieldErrors', () => {
    let parsedError: ApiError | undefined;
    service.createItem({ title: '' }).subscribe({
      error: (err: ApiError) => (parsedError = err)
    });

    const req = httpMock.expectOne('/api/items');
    req.flush(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { Title: ['Title must be between 1 and 120 characters.'] },
        traceId: '00-abc'
      },
      { status: 400, statusText: 'Bad Request' }
    );

    expect(parsedError?.isValidation).toBeTrue();
    expect(parsedError?.fieldErrors['title']).toEqual([
      'Title must be between 1 and 120 characters.'
    ]);
    expect(parsedError?.traceId).toBe('00-abc');
  });

  it('maps 409 Conflict ProblemDetails into isConflict ApiError', () => {
    let parsedError: ApiError | undefined;
    service
      .updateItem(sampleItem.id, {
        title: 'Test',
        status: 'open',
        priority: 'medium',
        version: 1
      })
      .subscribe({
        error: (err: ApiError) => (parsedError = err)
      });

    const req = httpMock.expectOne(`/api/items/${sampleItem.id}`);
    req.flush(
      {
        title: 'Concurrency conflict',
        status: 409,
        detail: 'The item was modified by another request.'
      },
      { status: 409, statusText: 'Conflict' }
    );

    expect(parsedError?.isConflict).toBeTrue();
    expect(parsedError?.status).toBe(409);
    expect(parsedError?.detail).toContain('modified by another request');
  });
});
