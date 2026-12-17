import {
  ChangeDetectionStrategy,
  Component,
  HostListener,
  OnInit,
  ViewChild,
  inject,
  signal
} from '@angular/core';
import { AnnouncerService } from '../../core/services/announcer.service';
import { BoardStateService } from './board-state.service';
import { BoardHeaderComponent } from './components/board-header.component';
import { DeleteDialogComponent } from './components/delete-dialog.component';
import { FilterSheetComponent } from './components/filter-sheet.component';
import { FilterSidebarComponent } from './components/filter-sidebar.component';
import { ItemEditorComponent } from './components/item-editor.component';
import { ItemFeedComponent } from './components/item-feed.component';
import { KpiStripComponent } from './components/kpi-strip.component';

@Component({
  selector: 'app-board-page',
  standalone: true,
  imports: [
    BoardHeaderComponent,
    FilterSidebarComponent,
    KpiStripComponent,
    ItemFeedComponent,
    ItemEditorComponent,
    DeleteDialogComponent,
    FilterSheetComponent
  ],
  providers: [BoardStateService],
  template: `
    <div
      class="app-shell"
      [attr.data-mobile-view]="store.mobileView()"
      [style.--inspector-width.px]="store.inspectorWidth()"
    >
      <a href="#main-feed" class="skip-link visually-hidden">Skip to ScratchBoard items</a>

      <!-- Centralized Live Announcement Regions -->
      <p class="visually-hidden" role="status">{{ announcer.loadingStatus() }}</p>
      <div class="visually-hidden" aria-live="polite" aria-atomic="true">
        {{ announcer.politeMessage() }}
      </div>
      <div class="visually-hidden" aria-live="assertive" aria-atomic="true">
        {{ announcer.assertiveMessage() }}
      </div>

      <!-- Application Header & Progressive-Disclosure Guide Notes -->
      <app-board-header
        [healthError]="store.healthError()"
        [theme]="store.theme()"
        [guideOpen]="store.guideOpen()"
        (checkHealth)="store.refreshHealth(true)"
        (toggleTheme)="store.toggleTheme()"
        (toggleGuide)="store.toggleGuide()"
        (closeGuide)="store.closeGuide()"
        (newItem)="onStartCreate()"
      />

      <!-- Error / Optimistic Conflict (409) / Service Unavailable (503) Banner -->
      @if (store.error(); as err) {
        <div class="error-banner" role="alert">
          <div class="error-banner-body">
            <svg
              width="20"
              height="20"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2.2"
              aria-hidden="true"
              style="flex-shrink:0;margin-top:2px"
            >
              <circle cx="12" cy="12" r="10"></circle>
              <line x1="12" y1="8" x2="12" y2="12"></line>
              <line x1="12" y1="16" x2="12.01" y2="16"></line>
            </svg>
            <div>
              <h2 class="error-banner-title">{{ err.title }}</h2>
              <p class="error-banner-detail">{{ err.detail }}</p>
              <code class="error-banner-code">
                HTTP {{ err.status || 'Network' }} · {{ err.isConflict ? 'Version mismatch' : '/api/items' }}
                @if (err.traceId) {
                  · traceId {{ err.traceId }}
                }
              </code>
            </div>
          </div>
          <div class="error-banner-actions">
            <button
              type="button"
              class="btn btn-primary"
              (click)="store.reloadAfterConflictOrError()"
            >
              {{ err.isConflict ? 'Reload Latest' : 'Retry Sync' }}
            </button>
            <button type="button" class="btn" (click)="store.dismissError()">Dismiss</button>
          </div>
        </div>
      }

      <!-- Three-Tier Responsive Workspace Grid -->
      <div class="workspace-grid">
        <app-filter-sidebar
          [counts]="store.counts()"
          [categories]="store.categories()"
          [statusFilter]="store.statusFilter()"
          [priorityFilter]="store.priorityFilter()"
          [categoryFilter]="store.categoryFilter()"
          (statusChange)="store.setStatusFilter($event)"
          (priorityChange)="store.setPriorityFilter($event)"
          (categoryChange)="store.setCategoryFilter($event)"
        />

        <main class="feed-pane" id="main-feed" tabindex="-1" aria-label="ScratchBoard item list">
          <app-kpi-strip
            [counts]="store.counts()"
            [categoryCount]="store.categories().length"
            [statusFilter]="store.statusFilter()"
            (statusSelect)="store.setStatusFilter($event)"
          />

          <app-item-feed
            #feedCmp
            [items]="store.items()"
            [counts]="store.counts()"
            [loading]="store.loading()"
            [saving]="store.saving()"
            [seeding]="store.seeding()"
            [isDatabaseEmpty]="store.isDatabaseEmpty()"
            [isFilteredEmpty]="store.isFilteredEmpty()"
            [isEditMode]="store.mode() === 'edit'"
            [selectedId]="store.selectedId()"
            [statusFilter]="store.statusFilter()"
            [searchQuery]="store.searchQuery()"
            [sortOrder]="store.sortOrder()"
            [hasActiveFilters]="store.hasActiveFilters()"
            [extraFilterCount]="store.extraFilterCount()"
            (searchChange)="store.setSearchQuery($event)"
            (clearSearch)="store.clearSearchImmediately()"
            (sortChange)="store.setSortOrder($event)"
            (statusChange)="store.setStatusFilter($event)"
            (openFilterSheet)="openFilterSheet()"
            (clearFilters)="store.clearAllFilters()"
            (createFirst)="onStartCreate()"
            (seedStarters)="store.createStarterItems()"
            (toggleItem)="store.toggleItem($event)"
            (selectItem)="store.selectItem($event)"
          />
        </main>

        <!-- Accessible Pointer + Keyboard Split Resizer (Desktop) / Hinge Gutter (Unfolded) -->
        <div
          class="pane-resizer"
          [class.is-dragging]="isResizing()"
          [attr.role]="isDesktopTier() ? 'separator' : null"
          [attr.aria-orientation]="isDesktopTier() ? 'vertical' : null"
          [attr.aria-label]="isDesktopTier() ? 'Resize feed and editor panes' : null"
          [attr.aria-valuemin]="isDesktopTier() ? 320 : null"
          [attr.aria-valuemax]="isDesktopTier() ? 580 : null"
          [attr.aria-valuenow]="isDesktopTier() ? store.inspectorWidth() : null"
          [attr.tabindex]="isDesktopTier() ? 0 : null"
          [attr.aria-hidden]="isDesktopTier() ? null : 'true'"
          (pointerdown)="onResizerPointerDown($event)"
          (pointermove)="onResizerPointerMove($event)"
          (pointerup)="stopResizing()"
          (pointercancel)="stopResizing()"
          (keydown)="onResizerKeydown($event)"
        >
          <span class="grip-pill" aria-hidden="true"></span>
        </div>

        <section class="editor-pane" id="editor-pane" aria-label="Item inspector and editor">
          <app-item-editor
            #editorCmp
            [mode]="store.mode()"
            [selectedItem]="store.selectedItem()"
            [categories]="store.categories()"
            [loading]="store.loading()"
            [saving]="store.saving()"
            [apiError]="store.error()"
            [syncRevision]="store.editorSyncRevision()"
            (backToBoard)="store.setMobileView('board')"
            (newItem)="onStartCreate()"
            (cancelCreate)="store.cancelCreate()"
            (statusUpdate)="store.updateItemStatus($event.item, $event.status)"
            (createSubmit)="store.createItem($event)"
            (updateSubmit)="store.updateItem($event.id, $event.payload)"
            (deleteItem)="store.requestDelete($event)"
          />
        </section>
      </div>

      <!-- Tier 1 (< 640px) Bottom Segmented View Switcher -->
      <nav class="mobile-bottom-nav" aria-label="Workspace views">
        <button
          type="button"
          class="mobile-nav-btn"
          [attr.aria-current]="store.mobileView() === 'board' ? 'page' : null"
          (click)="store.setMobileView('board')"
        >
          <span>Board</span>
          <span class="count-pill">{{ store.counts().total }}</span>
        </button>
        <button
          type="button"
          class="mobile-nav-btn"
          [attr.aria-current]="store.mobileView() === 'editor' ? 'page' : null"
          (click)="store.setMobileView('editor')"
        >
          <span>{{ store.mode() === 'create' ? 'New Item' : 'Editor' }}</span>
        </button>
      </nav>
    </div>

    <!-- Native Modal <dialog>: Delete Confirmation -->
    <app-delete-dialog
      [item]="store.deleteTarget()"
      (confirmDelete)="store.confirmDelete($event)"
      (cancelDelete)="store.clearDeleteRequest()"
    />

    <!-- Native Modal <dialog>: Mobile/Unfolded Filters & Sort Bottom Sheet -->
    <app-filter-sheet
      #filterSheetCmp
      [sortOrder]="store.sortOrder()"
      [priorityFilter]="store.priorityFilter()"
      [categoryFilter]="store.categoryFilter()"
      [categories]="store.categories()"
      (sortChange)="store.setSortOrder($event)"
      (priorityChange)="store.setPriorityFilter($event)"
      (categoryChange)="store.setCategoryFilter($event)"
      (resetAll)="store.resetSheetFilters()"
    />

    <!-- Accessible Non-Intrusive Toast Notification Region -->
    <div class="toast-region" role="region" aria-label="Notifications">
      @for (toast of announcer.toasts(); track toast.id) {
        <div class="toast-card">
          <span>{{ toast.message }}</span>
          <button
            type="button"
            class="toast-close"
            aria-label="Dismiss notification"
            (click)="announcer.dismissToast(toast.id)"
          >
            &times;
          </button>
        </div>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BoardPageComponent implements OnInit {
  readonly store = inject(BoardStateService);
  readonly announcer = inject(AnnouncerService);

  @ViewChild('feedCmp') private feedCmp?: ItemFeedComponent;
  @ViewChild('editorCmp') private editorCmp?: ItemEditorComponent;
  @ViewChild('filterSheetCmp') private filterSheetCmp?: FilterSheetComponent;

  readonly isResizing = signal(false);
  readonly isDesktopTier = signal(this.computeIsDesktopTier());
  private resizeStartX = 0;
  private resizeStartWidth = 420;

  ngOnInit(): void {
    this.updateViewportTier();
    void this.store.initialize();
  }

  private computeIsDesktopTier(): boolean {
    if (typeof window === 'undefined') return true;
    const isDualSegment = window.matchMedia?.('(horizontal-viewport-segments: 2)').matches ?? false;
    return window.innerWidth >= 1021 && !isDualSegment;
  }

  @HostListener('window:resize')
  updateViewportTier(): void {
    this.isDesktopTier.set(this.computeIsDesktopTier());
  }

  onStartCreate(): void {
    this.store.startCreate();
    this.editorCmp?.focusTitle();
  }

  openFilterSheet(): void {
    this.filterSheetCmp?.open();
  }

  onResizerPointerDown(event: PointerEvent): void {
    if (!this.isDesktopTier()) return;
    this.isResizing.set(true);
    this.resizeStartX = event.clientX;
    this.resizeStartWidth = this.store.inspectorWidth();
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
  }

  onResizerPointerMove(event: PointerEvent): void {
    if (!this.isResizing()) return;
    const delta = this.resizeStartX - event.clientX;
    this.store.setInspectorWidth(this.resizeStartWidth + delta);
  }

  stopResizing(): void {
    this.isResizing.set(false);
  }

  onResizerKeydown(event: KeyboardEvent): void {
    if (!this.isDesktopTier()) return;
    if (event.key === 'ArrowLeft') {
      event.preventDefault();
      this.store.setInspectorWidth(this.store.inspectorWidth() + 24);
    } else if (event.key === 'ArrowRight') {
      event.preventDefault();
      this.store.setInspectorWidth(this.store.inspectorWidth() - 24);
    }
  }

  @HostListener('document:keydown', ['$event'])
  onDocumentKeydown(event: KeyboardEvent): void {
    if (this.store.deleteTarget() || this.filterSheetCmp?.isOpen) return;
    if (typeof window !== 'undefined' && window.innerWidth <= 1020) return;

    const active = document.activeElement;
    const inInput = active?.matches('input, textarea, select') ?? false;
    if (inInput) return;

    if (event.key === '/') {
      event.preventDefault();
      this.feedCmp?.focusSearch();
    } else if ((event.key === 'n' || event.key === 'N') && !event.ctrlKey && !event.metaKey && !event.altKey) {
      event.preventDefault();
      this.onStartCreate();
    } else if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.store.stepSelection(1);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.store.stepSelection(-1);
    }
  }
}
