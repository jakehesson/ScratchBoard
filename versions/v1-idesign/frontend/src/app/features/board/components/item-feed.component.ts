import { ChangeDetectionStrategy, Component, ElementRef, ViewChild, input, output } from '@angular/core';
import {
  ItemStatus,
  PRIORITY_META,
  STATUS_META,
  ScratchItemCountsDto,
  ScratchItemDto,
  ScratchItemSort
} from '../../../core/models/scratch-item.models';
import { formatRelativeTime } from '../../../shared/utils/time-format';

@Component({
  selector: 'app-item-feed',
  standalone: true,
  template: `
    <section class="feed-toolbar" aria-label="Search and filter controls">
      <div class="search-row">
        <div class="search-box">
          <svg
            class="search-icon"
            width="16"
            height="16"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2.2"
            aria-hidden="true"
          >
            <circle cx="11" cy="11" r="8"></circle>
            <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
          </svg>
          <label for="search-input" class="visually-hidden">
            Search items by title, description, category, or tags
          </label>
          <input
            #searchInputEl
            id="search-input"
            class="search-input"
            type="search"
            maxlength="100"
            [value]="searchQuery()"
            (input)="onSearchInput($event)"
            placeholder="Search title, notes, category, tags…"
            autocomplete="off"
          />
          @if (searchQuery().length > 0) {
            <button
              type="button"
              class="search-clear"
              aria-label="Clear search"
              (click)="onClearSearch()"
            >
              &times;
            </button>
          }
        </div>

        <label for="sort-select" class="visually-hidden">Sort items</label>
        <select
          id="sort-select"
          class="sort-select desktop-only-sort"
          aria-label="Sort items"
          [value]="sortOrder()"
          (change)="onSortChange($event)"
        >
          <option value="updated_desc">Updated (Newest)</option>
          <option value="created_desc">Created (Newest)</option>
          <option value="priority_desc">Priority (High &rarr; Low)</option>
          <option value="status_asc">Status (Open &rarr; Done)</option>
          <option value="title_asc">Title (A &ndash; Z)</option>
        </select>
      </div>

      <!-- Horizontally Scrollable Compact / Unfolded Filter Strip -->
      <div
        class="compact-filter-strip"
        role="region"
        tabindex="0"
        aria-label="Quick status filters"
      >
        <div class="compact-chips-inner">
          @for (s of statusOptions(counts()); track s.id) {
            <button
              type="button"
              class="filter-chip"
              [attr.aria-pressed]="statusFilter() === s.id"
              (click)="statusChange.emit(s.id)"
            >
              {{ s.label }} ({{ s.count }})
            </button>
          }
        </div>
        <button
          type="button"
          class="filter-chip"
          aria-haspopup="dialog"
          (click)="openFilterSheet.emit()"
        >
          <svg
            width="14"
            height="14"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2.2"
            aria-hidden="true"
          >
            <line x1="4" y1="6" x2="20" y2="6"></line>
            <line x1="7" y1="12" x2="17" y2="12"></line>
            <line x1="10" y1="18" x2="14" y2="18"></line>
          </svg>
          <span>{{ extraFilterCount() > 0 ? 'Filters (' + extraFilterCount() + ')' : 'Filters & Sort' }}</span>
        </button>
      </div>

      <div class="active-filters-bar">
        <span>
          @if (loading()) {
            Syncing items from /api/items…
          } @else if (counts().total === 0) {
            0 items
          } @else {
            Showing {{ items().length }} of {{ counts().total }} items
          }
        </span>
        @if (hasActiveFilters()) {
          <button
            type="button"
            class="btn btn-ghost btn-compact"
            (click)="clearFilters.emit()"
          >
            Clear filters
          </button>
        }
      </div>
    </section>

    @if (loading()) {
      <!-- Loading Skeleton (aria-busy + inert + aria-hidden) -->
      <section class="skeleton" id="feed-skeleton" aria-busy="true" inert aria-hidden="true">
        <div class="skel-card">
          <div class="skel-row"><div class="skel-circle"></div><div class="skel-bar title"></div></div>
          <div class="skel-bar line1"></div>
          <div class="skel-bar line2"></div>
          <div class="skel-row"><div class="skel-chip"></div><div class="skel-chip"></div></div>
        </div>
        <div class="skel-card">
          <div class="skel-row"><div class="skel-circle"></div><div class="skel-bar title" style="inline-size:54%"></div></div>
          <div class="skel-bar line1"></div>
          <div class="skel-bar line2" style="inline-size:48%"></div>
          <div class="skel-row"><div class="skel-chip"></div><div class="skel-chip"></div></div>
        </div>
        <div class="skel-card">
          <div class="skel-row"><div class="skel-circle"></div><div class="skel-bar title" style="inline-size:76%"></div></div>
          <div class="skel-bar line1"></div>
          <div class="skel-bar line2" style="inline-size:70%"></div>
          <div class="skel-row"><div class="skel-chip"></div><div class="skel-chip"></div></div>
        </div>
      </section>
    } @else if (isDatabaseEmpty()) {
      <!-- Empty State: Zero Persisted Items -->
      <section class="empty-state" aria-label="Empty board">
        <svg
          width="48"
          height="48"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          stroke-width="1.6"
          aria-hidden="true"
          style="color:var(--accent)"
        >
          <rect x="4" y="3" width="16" height="18" rx="3"></rect>
          <path d="M8 9h8M8 13h5"></path>
          <circle cx="16.5" cy="16.5" r="3.5" fill="var(--accent-soft)"></circle>
          <path d="M16.5 15v3M15 16.5h3"></path>
        </svg>
        <h2>Your ScratchBoard is clear</h2>
        <p>
          Capture tasks, architecture spikes, and quick engineering notes in one focused workspace.
        </p>
        <div class="empty-actions">
          <button type="button" class="btn btn-primary" (click)="createFirst.emit()">
            + Create First Item
          </button>
          <button
            type="button"
            class="btn"
            [disabled]="seeding()"
            (click)="seedStarters.emit()"
          >
            {{ seeding() ? 'Adding Starter Notes…' : 'Add Starter Notes' }}
          </button>
        </div>
      </section>
    } @else if (isFilteredEmpty()) {
      <!-- Empty State: No Items Match Active Filters -->
      <section class="empty-state" aria-label="No matching items">
        <h2>No matching items</h2>
        <p>
          No ScratchBoard items match your current status, priority, category, or search filters.
        </p>
        <div class="empty-actions">
          <button type="button" class="btn btn-primary" (click)="clearFilters.emit()">
            Clear All Filters
          </button>
        </div>
      </section>
    } @else {
      <!-- Populated Item Feed -->
      <ul class="item-list" role="list">
        @for (item of items(); track item.id) {
          <li
            class="item-card"
            [class.is-selected]="isEditMode() && selectedId() === item.id"
            [class.is-done]="item.isCompleted"
          >
            <button
              type="button"
              class="toggle-check"
              [attr.aria-pressed]="item.isCompleted"
              [attr.aria-label]="item.isCompleted ? 'Mark ' + item.title + ' as open' : 'Mark ' + item.title + ' as done'"
              [disabled]="saving()"
              (click)="toggleItem.emit(item)"
            >
              @if (item.isCompleted) {
                &#10003;
              }
            </button>

            <button
              type="button"
              class="item-select-btn"
              [attr.aria-current]="isEditMode() && selectedId() === item.id ? 'true' : null"
              (click)="selectItem.emit(item.id)"
            >
              <div class="item-card-top">
                <h3 class="item-card-title">{{ item.title }}</h3>
              </div>
              @if (item.description) {
                <p class="item-card-desc">{{ item.description }}</p>
              }
              <div class="item-card-meta">
                <span class="badge" [class]="'badge badge-status-' + item.status">
                  <span aria-hidden="true">{{ statusMeta[item.status].icon }}</span>
                  <span>{{ statusMeta[item.status].label }}</span>
                </span>
                <span class="badge" [class]="'badge badge-prio-' + item.priority">
                  <span aria-hidden="true">{{ priorityMeta[item.priority].icon }}</span>
                  <span>{{ priorityMeta[item.priority].label }}</span>
                </span>
                @if (item.category) {
                  <span class="badge badge-category">{{ item.category }}</span>
                }
                @for (tag of item.tags.slice(0, 3); track tag) {
                  <span class="tag-pill">#{{ tag }}</span>
                }
                @if (item.tags.length > 3) {
                  <span class="tag-pill">+{{ item.tags.length - 3 }}</span>
                }
                <span class="item-time">v{{ item.version }} &middot; {{ relativeTime(item.updatedAt) }}</span>
              </div>
            </button>
          </li>
        }
      </ul>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ItemFeedComponent {
  readonly items = input.required<ScratchItemDto[]>();
  readonly counts = input.required<ScratchItemCountsDto>();
  readonly loading = input.required<boolean>();
  readonly saving = input.required<boolean>();
  readonly seeding = input.required<boolean>();
  readonly isDatabaseEmpty = input.required<boolean>();
  readonly isFilteredEmpty = input.required<boolean>();
  readonly isEditMode = input.required<boolean>();
  readonly selectedId = input.required<string | null>();
  readonly statusFilter = input.required<ItemStatus | 'all'>();
  readonly searchQuery = input.required<string>();
  readonly sortOrder = input.required<ScratchItemSort>();
  readonly hasActiveFilters = input.required<boolean>();
  readonly extraFilterCount = input.required<number>();

  readonly searchChange = output<string>();
  readonly clearSearch = output<void>();
  readonly sortChange = output<ScratchItemSort>();
  readonly statusChange = output<ItemStatus | 'all'>();
  readonly openFilterSheet = output<void>();
  readonly clearFilters = output<void>();
  readonly createFirst = output<void>();
  readonly seedStarters = output<void>();
  readonly toggleItem = output<ScratchItemDto>();
  readonly selectItem = output<string>();

  @ViewChild('searchInputEl') private searchInputEl?: ElementRef<HTMLInputElement>;

  readonly statusMeta = STATUS_META;
  readonly priorityMeta = PRIORITY_META;

  focusSearch(): void {
    this.searchInputEl?.nativeElement.focus();
  }

  onSearchInput(event: Event): void {
    const val = (event.target as HTMLInputElement).value;
    this.searchChange.emit(val);
  }

  onClearSearch(): void {
    this.clearSearch.emit();
    this.searchInputEl?.nativeElement.focus();
  }

  onSortChange(event: Event): void {
    const val = (event.target as HTMLSelectElement).value as ScratchItemSort;
    this.sortChange.emit(val);
  }

  statusOptions(c: ScratchItemCountsDto): Array<{ id: ItemStatus | 'all'; label: string; count: number }> {
    return [
      { id: 'all', label: 'All', count: c.total },
      { id: 'open', label: 'Open', count: c.open },
      { id: 'in_progress', label: 'In Progress', count: c.inProgress },
      { id: 'done', label: 'Done', count: c.done }
    ];
  }

  relativeTime(iso: string): string {
    return formatRelativeTime(iso);
  }
}
