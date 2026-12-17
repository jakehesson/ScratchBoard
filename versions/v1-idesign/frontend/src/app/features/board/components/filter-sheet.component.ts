import { ChangeDetectionStrategy, Component, ElementRef, ViewChild, input, output } from '@angular/core';
import { ItemPriority, ScratchItemSort } from '../../../core/models/scratch-item.models';

@Component({
  selector: 'app-filter-sheet',
  standalone: true,
  template: `
    <dialog
      #sheetEl
      id="mobile-filter-sheet"
      class="bottom-sheet"
      aria-labelledby="filter-sheet-title"
      closedby="any"
      (pointerdown)="onPointerDown($event)"
      (pointerup)="onPointerUp($event)"
    >
      <div class="sheet-handle" aria-hidden="true"></div>
      <div class="dialog-content">
        <div style="display:flex;align-items:center;justify-content:space-between;gap:0.5rem;">
          <h1 class="dialog-title" id="filter-sheet-title">Filters &amp; Sort</h1>
          <button type="button" class="btn btn-ghost" (click)="resetAll.emit()">Reset All</button>
        </div>

        <div class="field">
          <label for="sheet-sort-select">Sort Order</label>
          <select
            id="sheet-sort-select"
            class="field-select"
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

        <div class="field">
          <span class="field-group-label">Priority</span>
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

        <div class="field">
          <span class="field-group-label">Category</span>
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

        <div class="dialog-actions">
          <button
            type="button"
            class="btn btn-primary"
            style="inline-size:100%;"
            (click)="close()"
          >
            Apply &amp; View Results
          </button>
        </div>
      </div>
    </dialog>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FilterSheetComponent {
  readonly sortOrder = input.required<ScratchItemSort>();
  readonly priorityFilter = input.required<ItemPriority | 'all'>();
  readonly categoryFilter = input.required<string>();
  readonly categories = input.required<string[]>();

  readonly sortChange = output<ScratchItemSort>();
  readonly priorityChange = output<ItemPriority | 'all'>();
  readonly categoryChange = output<string>();
  readonly resetAll = output<void>();

  @ViewChild('sheetEl') private sheetEl?: ElementRef<HTMLDialogElement>;
  private pressedOutside = false;

  readonly priorityOptions: Array<{ id: ItemPriority | 'all'; label: string }> = [
    { id: 'all', label: 'All' },
    { id: 'high', label: 'High' },
    { id: 'medium', label: 'Medium' },
    { id: 'low', label: 'Low' }
  ];

  open(): void {
    this.sheetEl?.nativeElement.showModal();
  }

  close(): void {
    this.sheetEl?.nativeElement.close();
  }

  get isOpen(): boolean {
    return this.sheetEl?.nativeElement.open ?? false;
  }

  onSortChange(event: Event): void {
    const val = (event.target as HTMLSelectElement).value as ScratchItemSort;
    this.sortChange.emit(val);
  }

  // Fallback light-dismiss when browser lacks native <dialog closedby="any">
  onPointerDown(event: PointerEvent): void {
    if ('closedBy' in HTMLDialogElement.prototype) return;
    this.pressedOutside = this.isOutside(event);
  }

  onPointerUp(event: PointerEvent): void {
    if ('closedBy' in HTMLDialogElement.prototype) return;
    if (this.pressedOutside && this.isOutside(event)) {
      this.close();
    }
    this.pressedOutside = false;
  }

  private isOutside(event: PointerEvent): boolean {
    const dlg = this.sheetEl?.nativeElement;
    if (!dlg) return false;
    const r = dlg.getBoundingClientRect();
    return (
      event.clientX < r.left ||
      event.clientX > r.right ||
      event.clientY < r.top ||
      event.clientY > r.bottom
    );
  }
}
