import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ScratchItemDto, ScratchItemListResponse } from '../../core/models/scratch-item.models';
import { AnnouncerService } from '../../core/services/announcer.service';
import { BoardPageComponent } from './board-page.component';

describe('BoardPageComponent', () => {
  let fixture: ComponentFixture<BoardPageComponent>;
  let httpMock: HttpTestingController;

  const item1: ScratchItemDto = {
    id: '4f2a9c10-7b11-4e92-a31c-100000000001',
    title: 'Enforce IDesign closed layers',
    description: 'Check Managers -> Engines -> ResourceAccess',
    status: 'in_progress',
    isCompleted: false,
    priority: 'high',
    category: 'Architecture',
    tags: ['idesign', 'dotnet'],
    version: 2,
    createdAt: '2026-12-16T05:00:00.0000000Z',
    updatedAt: '2026-12-16T06:00:00.0000000Z',
    completedAt: null
  };

  const item2: ScratchItemDto = {
    id: '4f2a9c10-7b11-4e92-a31c-100000000002',
    title: 'Configure Nginx reverse proxy',
    description: 'Proxy /api/ and /health to api:8080',
    status: 'open',
    isCompleted: false,
    priority: 'medium',
    category: 'DevOps',
    tags: ['nginx'],
    version: 1,
    createdAt: '2026-12-16T04:00:00.0000000Z',
    updatedAt: '2026-12-16T05:30:00.0000000Z',
    completedAt: null
  };

  const populatedResponse: ScratchItemListResponse = {
    items: [item1, item2],
    totalCount: 2,
    counts: { total: 2, open: 1, inProgress: 1, done: 0, highPriorityOpen: 1 },
    categories: ['Architecture', 'DevOps']
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardPageComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    fixture = TestBed.createComponent(BoardPageComponent);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  async function flushMicrotasks(): Promise<void> {
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
    await fixture.whenStable();
  }

  function flushInitialLoad(listRes: ScratchItemListResponse = populatedResponse): void {
    fixture.detectChanges();
    const listReq = httpMock.expectOne((r) => r.url === '/api/items');
    const healthReq = httpMock.expectOne('/health');

    // While loading, skeleton should be rendered
    expect(fixture.nativeElement.querySelector('#feed-skeleton')).not.toBeNull();

    listReq.flush(listRes);
    healthReq.flush({
      status: 'Healthy',
      checks: { database: 'Healthy' },
      timestampUtc: '2026-12-16T06:10:00.0000000Z'
    });
  }

  it('renders loading skeleton then populated items, KPI counts, and selects first item', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('#feed-skeleton')).toBeNull();
    expect(el.querySelectorAll('.item-card').length).toBe(2);
    expect(el.textContent).toContain('Enforce IDesign closed layers');
    expect(el.textContent).toContain('Showing 2 of 2 items');

    const titleInput = el.querySelector('#field-title') as HTMLInputElement;
    expect(titleInput.value).toBe(item1.title);
  });

  it('toggles item completion via PATCH /api/items/{id}/toggle', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const toggleBtn = fixture.nativeElement.querySelector('.toggle-check') as HTMLButtonElement;
    toggleBtn.click();
    fixture.detectChanges();

    const toggleReq = httpMock.expectOne(`/api/items/${item1.id}/toggle`);
    expect(toggleReq.request.method).toBe('PATCH');
    expect(toggleReq.request.body).toEqual({ version: 2 });

    const doneItem: ScratchItemDto = {
      ...item1,
      status: 'done',
      isCompleted: true,
      version: 3,
      completedAt: '2026-12-16T06:20:00.0000000Z'
    };
    toggleReq.flush(doneItem);
    await fixture.whenStable();

    const refreshReq = httpMock.expectOne((r) => r.url === '/api/items');
    refreshReq.flush({
      items: [doneItem, item2],
      totalCount: 2,
      counts: { total: 2, open: 1, inProgress: 0, done: 1, highPriorityOpen: 0 },
      categories: ['Architecture', 'DevOps']
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.item-card.is-done')).not.toBeNull();
  });

  it('creates a new item with post-interaction validation', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const newBtn = el.querySelector('#new-item-btn') as HTMLButtonElement;
    newBtn.click();
    fixture.detectChanges();

    // Submit empty title -> should show validation error without calling API
    const form = el.querySelector('form.editor-form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const titleInput = el.querySelector('#field-title') as HTMLInputElement;
    expect(titleInput.getAttribute('aria-invalid')).toBe('true');

    // Fill title and submit
    titleInput.value = 'Add unit tests';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const createReq = httpMock.expectOne('/api/items');
    expect(createReq.request.method).toBe('POST');
    expect(createReq.request.body.title).toBe('Add unit tests');

    const createdItem: ScratchItemDto = {
      ...item2,
      id: '4f2a9c10-7b11-4e92-a31c-100000000003',
      title: 'Add unit tests',
      version: 1
    };
    createReq.flush(createdItem, { status: 201, statusText: 'Created' });
    await fixture.whenStable();

    const refreshReq = httpMock.expectOne((r) => r.url === '/api/items');
    refreshReq.flush({
      items: [createdItem, item1, item2],
      totalCount: 3,
      counts: { total: 3, open: 2, inProgress: 1, done: 0, highPriorityOpen: 1 },
      categories: ['Architecture', 'DevOps']
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.textContent).toContain('Showing 3 of 3 items');
  });

  it('displays 409 conflict banner and reloads latest item on click', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const form = el.querySelector('form.editor-form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const putReq = httpMock.expectOne(`/api/items/${item1.id}`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush(
      {
        title: 'Concurrency conflict',
        status: 409,
        detail: 'The item was modified by another request.'
      },
      { status: 409, statusText: 'Conflict' }
    );

    await fixture.whenStable();
    fixture.detectChanges();

    const banner = el.querySelector('.error-banner') as HTMLElement;
    expect(banner).not.toBeNull();
    expect(banner.textContent).toContain('Concurrency conflict');

    const reloadBtn = banner.querySelector('button.btn-primary') as HTMLButtonElement;
    expect(reloadBtn.textContent?.trim()).toBe('Reload Latest');
    reloadBtn.click();
    fixture.detectChanges();

    const refreshList = httpMock.expectOne((r) => r.url === '/api/items');
    const updatedItem1 = { ...item1, version: 5, title: 'Server-updated title' };
    refreshList.flush({
      items: [updatedItem1, item2],
      totalCount: 2,
      counts: { total: 2, open: 1, inProgress: 1, done: 0, highPriorityOpen: 1 },
      categories: ['Architecture', 'DevOps']
    });

    await fixture.whenStable();
    const getItemReq = httpMock.expectOne(`/api/items/${item1.id}`);
    getItemReq.flush(updatedItem1);
    await fixture.whenStable();

    const healthReq = httpMock.expectOne('/health');
    healthReq.flush({
      status: 'Healthy',
      checks: { database: 'Healthy' },
      timestampUtc: '2026-12-16T06:22:00.0000000Z'
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelector('.error-banner')).toBeNull();
    expect((el.querySelector('#field-title') as HTMLInputElement).value).toBe('Server-updated title');
  });

  it('shows database empty state and filtered empty state appropriately', async () => {
    flushInitialLoad({
      items: [],
      totalCount: 0,
      counts: { total: 0, open: 0, inProgress: 0, done: 0, highPriorityOpen: 0 },
      categories: []
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Your ScratchBoard is clear');

    // Now test filtered-empty state
    const kpiOpen = el.querySelectorAll('.kpi-card')[1] as HTMLButtonElement;
    kpiOpen.click();
    fixture.detectChanges();

    const filteredReq = httpMock.expectOne(
      (r) => r.url === '/api/items' && r.params.get('status') === 'open'
    );
    filteredReq.flush({
      items: [],
      totalCount: 0,
      counts: { total: 2, open: 0, inProgress: 1, done: 1, highPriorityOpen: 0 },
      categories: ['Backend']
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.textContent).toContain('No matching items');
    expect(el.textContent).toContain('Clear All Filters');
  });

  it('updates status via editor segment and deletes item after dialog confirmation', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const statusButtons = el.querySelectorAll('.status-segment .seg-btn') as NodeListOf<HTMLButtonElement>;
    // Click "Done" segment button
    statusButtons[2].click();
    fixture.detectChanges();

    const statusReq = httpMock.expectOne(`/api/items/${item1.id}/status`);
    expect(statusReq.request.method).toBe('PATCH');
    expect(statusReq.request.body).toEqual({ status: 'done', version: 2 });
    const updatedItem1: ScratchItemDto = { ...item1, status: 'done', isCompleted: true, version: 3 };
    statusReq.flush(updatedItem1);
    await fixture.whenStable();

    const afterStatusList = httpMock.expectOne((r) => r.url === '/api/items');
    afterStatusList.flush({
      items: [updatedItem1, item2],
      totalCount: 2,
      counts: { total: 2, open: 1, inProgress: 0, done: 1, highPriorityOpen: 0 },
      categories: ['Architecture', 'DevOps']
    });

    await flushMicrotasks();
    fixture.detectChanges();

    // Trigger Delete button -> opens native <dialog> -> close with returnValue 'delete'
    const deleteBtn = el.querySelector('.editor-footer .btn-danger-outline') as HTMLButtonElement;
    expect(deleteBtn.disabled).toBeFalse();
    deleteBtn.click();
    fixture.detectChanges();
    await flushMicrotasks();

    const dialog = el.querySelector('#delete-dialog') as HTMLDialogElement;
    expect(dialog.isConnected).toBeTrue();
    expect(dialog.open).toBeTrue();
    dialog.close('delete');
    await new Promise((resolve) => setTimeout(resolve, 25));
    await flushMicrotasks();
    fixture.detectChanges();

    const deleteReq = httpMock.expectOne(`/api/items/${item1.id}`);
    expect(deleteReq.request.method).toBe('DELETE');
    deleteReq.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    const afterDeleteList = httpMock.expectOne((r) => r.url === '/api/items');
    afterDeleteList.flush({
      items: [item2],
      totalCount: 1,
      counts: { total: 1, open: 1, inProgress: 0, done: 0, highPriorityOpen: 0 },
      categories: ['DevOps']
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelectorAll('.item-card').length).toBe(1);
    expect(el.textContent).toContain('Showing 1 of 1 items');
  });

  it('creates starter items cleanly from database empty state', async () => {
    flushInitialLoad({
      items: [],
      totalCount: 0,
      counts: { total: 0, open: 0, inProgress: 0, done: 0, highPriorityOpen: 0 },
      categories: []
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const seedBtn = Array.from(el.querySelectorAll('.empty-actions button')).find((btn) =>
      btn.textContent?.includes('Add Starter Notes')
    ) as HTMLButtonElement;
    expect(seedBtn).toBeDefined();
    seedBtn.click();
    fixture.detectChanges();

    const postReqs = httpMock.match((r) => r.method === 'POST' && r.url === '/api/items');
    expect(postReqs.length).toBe(3);

    const createdItems: ScratchItemDto[] = postReqs.map((req, idx) => {
      const body = req.request.body;
      const dto: ScratchItemDto = {
        id: `4f2a9c10-7b11-4e92-a31c-20000000000${idx + 1}`,
        title: body.title,
        description: body.description ?? null,
        status: body.status,
        isCompleted: body.status === 'done',
        priority: body.priority,
        category: body.category ?? null,
        tags: body.tags ?? [],
        version: 1,
        createdAt: '2026-12-16T07:00:00.0000000Z',
        updatedAt: '2026-12-16T07:00:00.0000000Z',
        completedAt: body.status === 'done' ? '2026-12-16T07:00:00.0000000Z' : null
      };
      req.flush(dto, { status: 201, statusText: 'Created' });
      return dto;
    });

    await flushMicrotasks();

    const refreshReq = httpMock.expectOne((r) => r.method === 'GET' && r.url === '/api/items');
    refreshReq.flush({
      items: createdItems,
      totalCount: 3,
      counts: { total: 3, open: 1, inProgress: 1, done: 1, highPriorityOpen: 0 },
      categories: ['Architecture', 'Backend', 'UX']
    });

    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelectorAll('.item-card').length).toBe(3);
    expect(el.textContent).toContain('Showing 3 of 3 items');
  });

  it('opens FilterSheetComponent and applies priority, category, and sort filters', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const openSheetBtn = Array.from(el.querySelectorAll('.compact-filter-strip button')).find((b) =>
      b.textContent?.includes('Filters')
    ) as HTMLButtonElement;
    expect(openSheetBtn).toBeDefined();
    openSheetBtn.click();
    fixture.detectChanges();

    const sheet = el.querySelector('#mobile-filter-sheet') as HTMLDialogElement;
    expect(sheet.open).toBeTrue();

    // Change sort order in sheet
    const sheetSort = sheet.querySelector('#sheet-sort-select') as HTMLSelectElement;
    sheetSort.value = 'priority_desc';
    sheetSort.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    const sortReq = httpMock.expectOne(
      (r) => r.url === '/api/items' && r.params.get('sort') === 'priority_desc'
    );
    sortReq.flush(populatedResponse);
    await fixture.whenStable();

    // Select High priority chip in sheet
    const highChip = Array.from(sheet.querySelectorAll('.filter-chip')).find(
      (btn) => btn.textContent?.trim() === 'High'
    ) as HTMLButtonElement;
    highChip.click();
    fixture.detectChanges();

    const prioReq = httpMock.expectOne(
      (r) =>
        r.url === '/api/items' &&
        r.params.get('sort') === 'priority_desc' &&
        r.params.get('priority') === 'high'
    );
    prioReq.flush({
      items: [item1],
      totalCount: 1,
      counts: { total: 2, open: 1, inProgress: 1, done: 0, highPriorityOpen: 1 },
      categories: ['Architecture', 'DevOps']
    });
    await fixture.whenStable();

    // Select Architecture category chip in sheet
    const archChip = Array.from(sheet.querySelectorAll('.filter-chip')).find(
      (btn) => btn.textContent?.trim() === 'Architecture'
    ) as HTMLButtonElement;
    archChip.click();
    fixture.detectChanges();

    const catReq = httpMock.expectOne(
      (r) =>
        r.url === '/api/items' &&
        r.params.get('sort') === 'priority_desc' &&
        r.params.get('priority') === 'high' &&
        r.params.get('category') === 'Architecture'
    );
    catReq.flush({
      items: [item1],
      totalCount: 1,
      counts: { total: 2, open: 1, inProgress: 1, done: 0, highPriorityOpen: 1 },
      categories: ['Architecture', 'DevOps']
    });
    await fixture.whenStable();
    fixture.detectChanges();

    // Close sheet via Apply & View Results button
    const applyBtn = sheet.querySelector('.dialog-actions button.btn-primary') as HTMLButtonElement;
    applyBtn.click();
    fixture.detectChanges();
    expect(sheet.open).toBeFalse();
  });

  it('shows 503 error banner, skips false success toast on failed retry, and recovers on retry', async () => {
    const announcer = TestBed.inject(AnnouncerService);
    fixture.detectChanges();

    const listReq1 = httpMock.expectOne((r) => r.url === '/api/items');
    const healthReq1 = httpMock.expectOne('/health');

    listReq1.flush(
      { title: 'Service unavailable', status: 503, detail: 'SQLite database busy.' },
      { status: 503, statusText: 'Service Unavailable' }
    );
    healthReq1.flush(
      { status: 'Unhealthy', checks: { database: 'Locked' } },
      { status: 503, statusText: 'Service Unavailable' }
    );

    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const banner = el.querySelector('.error-banner') as HTMLElement;
    expect(banner).not.toBeNull();
    expect(banner.textContent).toContain('HTTP 503');
    const retryBtn = banner.querySelector('button.btn-primary') as HTMLButtonElement;
    expect(retryBtn.textContent?.trim()).toBe('Retry Sync');

    // First retry fails with 503 -> must NOT show false success toast
    retryBtn.click();
    fixture.detectChanges();

    const listReq2 = httpMock.expectOne((r) => r.url === '/api/items');
    listReq2.flush(
      { title: 'Service unavailable', status: 503, detail: 'Still unavailable.' },
      { status: 503, statusText: 'Service Unavailable' }
    );
    await flushMicrotasks();
    fixture.detectChanges();

    expect(el.querySelector('.error-banner')).not.toBeNull();
    expect(announcer.toasts().some((t) => t.message.includes('Reloaded latest items'))).toBeFalse();

    // Second retry succeeds -> clears banner and shows reload toast
    (el.querySelector('.error-banner button.btn-primary') as HTMLButtonElement).click();
    fixture.detectChanges();

    const listReq3 = httpMock.expectOne((r) => r.url === '/api/items');
    listReq3.flush(populatedResponse);
    await fixture.whenStable();

    const healthReq2 = httpMock.expectOne('/health');
    healthReq2.flush({
      status: 'Healthy',
      checks: { database: 'Healthy' },
      timestampUtc: '2026-12-16T07:10:00.0000000Z'
    });

    await flushMicrotasks();
    fixture.detectChanges();

    expect(el.querySelector('.error-banner')).toBeNull();
    expect(announcer.toasts().some((t) => t.message.includes('Reloaded latest items'))).toBeTrue();
  });

  it('rolls back draftStatus on PATCH /status failure and preserves dirty title/description on status-only success', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const titleInput = el.querySelector('#field-title') as HTMLInputElement;
    const descInput = el.querySelector('#field-description') as HTMLTextAreaElement;

    // Make dirty edits in title & description
    titleInput.value = 'Unsaved edited title';
    titleInput.dispatchEvent(new Event('input'));
    descInput.value = 'Unsaved edited description';
    descInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    // Click "Done" status segment -> fails with 503
    const statusButtons = el.querySelectorAll('.status-segment .seg-btn') as NodeListOf<HTMLButtonElement>;
    statusButtons[2].click();
    fixture.detectChanges();

    const failStatusReq = httpMock.expectOne(`/api/items/${item1.id}/status`);
    failStatusReq.flush(
      { title: 'Service unavailable', status: 503, detail: 'Database busy' },
      { status: 503, statusText: 'Service Unavailable' }
    );
    await flushMicrotasks();
    fixture.detectChanges();

    // draftStatus should roll back to 'in_progress' (button index 1) and dirty fields remain intact
    const refreshedButtons1 = el.querySelectorAll('.status-segment .seg-btn') as NodeListOf<HTMLButtonElement>;
    expect(refreshedButtons1[1].getAttribute('aria-pressed')).toBe('true');
    expect(refreshedButtons1[2].getAttribute('aria-pressed')).toBe('false');
    expect((el.querySelector('#field-title') as HTMLInputElement).value).toBe('Unsaved edited title');
    expect((el.querySelector('#field-description') as HTMLTextAreaElement).value).toBe('Unsaved edited description');

    // Click "Done" again -> succeeds with version 3
    refreshedButtons1[2].click();
    fixture.detectChanges();

    const okStatusReq = httpMock.expectOne(`/api/items/${item1.id}/status`);
    const doneItem: ScratchItemDto = {
      ...item1,
      status: 'done',
      isCompleted: true,
      version: 3,
      updatedAt: '2026-12-16T07:15:00.0000000Z',
      completedAt: '2026-12-16T07:15:00.0000000Z'
    };
    okStatusReq.flush(doneItem);
    await fixture.whenStable();

    const afterStatusList = httpMock.expectOne((r) => r.url === '/api/items');
    afterStatusList.flush({
      items: [doneItem, item2],
      totalCount: 2,
      counts: { total: 2, open: 1, inProgress: 0, done: 1, highPriorityOpen: 0 },
      categories: ['Architecture', 'DevOps']
    });
    await flushMicrotasks();
    fixture.detectChanges();

    // Status should be 'done', version readout should be v3, and dirty title/description must still be preserved!
    const refreshedButtons2 = el.querySelectorAll('.status-segment .seg-btn') as NodeListOf<HTMLButtonElement>;
    expect(refreshedButtons2[2].getAttribute('aria-pressed')).toBe('true');
    expect((el.querySelector('#field-title') as HTMLInputElement).value).toBe('Unsaved edited title');
    expect((el.querySelector('#field-description') as HTMLTextAreaElement).value).toBe('Unsaved edited description');
    expect(el.querySelector('.editor-header .arch-tag')?.textContent?.trim()).toBe('v3');
  });

  it('ignores stale out-of-order loadItems responses when a newer request completes', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const component = fixture.componentInstance;

    // Issue request #1 (open) then before it resolves, issue request #2 (done)
    component.store.setStatusFilter('open');
    component.store.setStatusFilter('done');
    fixture.detectChanges();

    const openReq = httpMock.expectOne(
      (r) => r.url === '/api/items' && r.params.get('status') === 'open'
    );
    const doneReq = httpMock.expectOne(
      (r) => r.url === '/api/items' && r.params.get('status') === 'done'
    );

    const doneOnlyItem: ScratchItemDto = {
      ...item2,
      id: '4f2a9c10-7b11-4e92-a31c-999999999999',
      title: 'Completed newest result',
      status: 'done',
      isCompleted: true
    };
    const staleOpenItem: ScratchItemDto = {
      ...item1,
      title: 'Stale open result'
    };

    // Newer request (#2) completes first
    doneReq.flush({
      items: [doneOnlyItem],
      totalCount: 1,
      counts: { total: 2, open: 1, inProgress: 0, done: 1, highPriorityOpen: 0 },
      categories: ['DevOps']
    });
    await flushMicrotasks();
    fixture.detectChanges();

    expect(component.store.loading()).toBeFalse();
    expect(component.store.items().map((i) => i.title)).toEqual(['Completed newest result']);

    // Stale older request (#1) arrives late -> must be ignored
    openReq.flush({
      items: [staleOpenItem],
      totalCount: 1,
      counts: { total: 2, open: 1, inProgress: 0, done: 1, highPriorityOpen: 1 },
      categories: ['Architecture']
    });
    await flushMicrotasks();
    fixture.detectChanges();

    expect(component.store.loading()).toBeFalse();
    expect(component.store.items().map((i) => i.title)).toEqual(['Completed newest result']);
    expect(fixture.nativeElement.textContent).not.toContain('Stale open result');
  });

  it('removes pane-resizer from tab order when not in desktop tier', async () => {
    flushInitialLoad();
    await fixture.whenStable();
    fixture.detectChanges();

    const component = fixture.componentInstance;
    const el = fixture.nativeElement as HTMLElement;
    const resizer = el.querySelector('.pane-resizer') as HTMLElement;

    component.isDesktopTier.set(false);
    fixture.detectChanges();
    expect(resizer.getAttribute('tabindex')).toBeNull();
    expect(resizer.getAttribute('aria-hidden')).toBe('true');

    component.isDesktopTier.set(true);
    fixture.detectChanges();
    expect(resizer.getAttribute('tabindex')).toBe('0');
    expect(resizer.getAttribute('aria-hidden')).toBeNull();
  });
});
