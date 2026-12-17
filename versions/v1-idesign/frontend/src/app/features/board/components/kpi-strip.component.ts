import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ItemStatus, ScratchItemCountsDto } from '../../../core/models/scratch-item.models';

@Component({
  selector: 'app-kpi-strip',
  standalone: true,
  template: `
    <section class="kpi-strip-wrap" aria-label="Board summary metrics">
      <div class="kpi-grid">
        <button
          type="button"
          class="kpi-card"
          [attr.aria-pressed]="statusFilter() === 'all'"
          (click)="statusSelect.emit('all')"
        >
          <span class="kpi-label">Total</span>
          <span class="kpi-value">{{ counts().total }}</span>
          <span class="kpi-sub">{{ categoryCount() }} categories</span>
        </button>

        <button
          type="button"
          class="kpi-card"
          [attr.aria-pressed]="statusFilter() === 'open'"
          (click)="statusSelect.emit('open')"
        >
          <span class="kpi-label">Open</span>
          <span class="kpi-value">{{ counts().open }}</span>
          <span class="kpi-sub">
            @if (counts().highPriorityOpen > 0) {
              <span class="kpi-urgent">{{ counts().highPriorityOpen }} high active</span>
            } @else {
              All clear
            }
          </span>
        </button>

        <button
          type="button"
          class="kpi-card"
          [attr.aria-pressed]="statusFilter() === 'in_progress'"
          (click)="statusSelect.emit('in_progress')"
        >
          <span class="kpi-label">In Progress</span>
          <span class="kpi-value">{{ counts().inProgress }}</span>
          <span class="kpi-sub">Active work</span>
        </button>

        <button
          type="button"
          class="kpi-card"
          [attr.aria-pressed]="statusFilter() === 'done'"
          (click)="statusSelect.emit('done')"
        >
          <span class="kpi-label">Completed</span>
          <span class="kpi-value">{{ counts().done }}</span>
          <span class="kpi-sub">{{ completionPct() }}% done</span>
        </button>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class KpiStripComponent {
  readonly counts = input.required<ScratchItemCountsDto>();
  readonly categoryCount = input.required<number>();
  readonly statusFilter = input.required<ItemStatus | 'all'>();

  readonly statusSelect = output<ItemStatus | 'all'>();

  readonly completionPct = computed(() => {
    const c = this.counts();
    return c.total > 0 ? Math.round((c.done / c.total) * 100) : 0;
  });
}
