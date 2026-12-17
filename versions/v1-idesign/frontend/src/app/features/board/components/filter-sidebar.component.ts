import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import {
  ItemPriority,
  ItemStatus,
  ScratchItemCountsDto
} from '../../../core/models/scratch-item.models';

@Component({
  selector: 'app-filter-sidebar',
  standalone: true,
  template: `
    <aside class="filter-sidebar" aria-label="Workspace filters">
      <div class="sidebar-section">
        <div class="sidebar-head">
          <h2 class="sidebar-heading">Status</h2>
          <button
            type="button"
            class="btn-toggletip"
            [attr.aria-expanded]="tipOpen()"
            aria-controls="tip-filters"
            aria-label="Filter behavior help"
            (click)="tipOpen.set(!tipOpen())"
          >
            ?
          </button>
        </div>
        <div class="section-toggletip" id="tip-filters" [hidden]="!tipOpen()">
          Filters map directly to <code>GET /api/items?status=&amp;priority=&amp;category=&amp;q=&amp;sort=</code>.
        </div>
        <ul class="nav-list">
          @for (s of statusOptions(counts()); track s.id) {
            <li>
              <button
                type="button"
                class="nav-filter-btn"
                [attr.aria-pressed]="statusFilter() === s.id"
                (click)="statusChange.emit(s.id)"
              >
                <span class="nav-label-wrap">{{ s.label }}</span>
                <span class="count-pill">{{ s.count }}</span>
              </button>
            </li>
          }
        </ul>
      </div>

      <div class="sidebar-section">
        <h2 class="sidebar-heading">Priority</h2>
        <div class="sidebar-chips" role="group" aria-label="Filter by priority">
          @for (p of priorityOptions; track p.id) {
            <button
              type="button"
              class="filter-chip"
              [attr.aria-pressed]="priorityFilter() === p.id"
              (click)="priorityChange.emit(p.id)"
            >
              {{ p.label }}
            </button>
          }
        </div>
      </div>

      <div class="sidebar-section">
        <h2 class="sidebar-heading">Category</h2>
        <div class="sidebar-chips" role="group" aria-label="Filter by category">
          <button
            type="button"
            class="filter-chip"
            [attr.aria-pressed]="categoryFilter() === 'all'"
            (click)="categoryChange.emit('all')"
          >
            All
          </button>
          @for (cat of categories(); track cat) {
            <button
              type="button"
              class="filter-chip"
              [attr.aria-pressed]="categoryFilter().toLowerCase() === cat.toLowerCase()"
              (click)="categoryChange.emit(cat)"
            >
              {{ cat }}
            </button>
          }
        </div>
      </div>

      <div class="sidebar-footer">
        <div><strong>Storage:</strong> SQLite WAL · <code>/app/data</code></div>
        <div><strong>Proxy:</strong> Nginx <code>/api/</code> &rarr; .NET</div>
      </div>
    </aside>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FilterSidebarComponent {
  readonly counts = input.required<ScratchItemCountsDto>();
  readonly categories = input.required<string[]>();
  readonly statusFilter = input.required<ItemStatus | 'all'>();
  readonly priorityFilter = input.required<ItemPriority | 'all'>();
  readonly categoryFilter = input.required<string>();

  readonly statusChange = output<ItemStatus | 'all'>();
  readonly priorityChange = output<ItemPriority | 'all'>();
  readonly categoryChange = output<string>();

  readonly tipOpen = signal(false);

  readonly priorityOptions: Array<{ id: ItemPriority | 'all'; label: string }> = [
    { id: 'all', label: 'All' },
    { id: 'high', label: 'High' },
    { id: 'medium', label: 'Medium' },
    { id: 'low', label: 'Low' }
  ];

  statusOptions(c: ScratchItemCountsDto): Array<{ id: ItemStatus | 'all'; label: string; count: number }> {
    return [
      { id: 'all', label: 'All Items', count: c.total },
      { id: 'open', label: 'Open', count: c.open },
      { id: 'in_progress', label: 'In Progress', count: c.inProgress },
      { id: 'done', label: 'Done', count: c.done }
    ];
  }
}
