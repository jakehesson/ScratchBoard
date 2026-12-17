import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Input,
  OnChanges,
  SimpleChanges,
  ViewChild,
  output
} from '@angular/core';
import { ScratchItemDto } from '../../../core/models/scratch-item.models';

@Component({
  selector: 'app-delete-dialog',
  standalone: true,
  template: `
    <dialog
      #dialogEl
      id="delete-dialog"
      aria-labelledby="delete-dialog-title"
      closedby="closerequest"
      (close)="onDialogClose()"
    >
      <form method="dialog" class="dialog-content">
        <h1 class="dialog-title" id="delete-dialog-title">Delete this ScratchBoard item?</h1>
        <p class="dialog-desc">
          This permanently removes <strong>{{ item?.title }}</strong> from SQLite storage
          (<code>DELETE /api/items/{{ '{id}' }}</code>).
        </p>
        <div class="dialog-actions">
          <button type="submit" class="btn" value="cancel" autofocus>Cancel</button>
          <button type="submit" class="btn btn-danger" value="delete">Delete Item</button>
        </div>
      </form>
    </dialog>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class DeleteDialogComponent implements AfterViewInit, OnChanges {
  @Input() item: ScratchItemDto | null = null;

  readonly confirmDelete = output<ScratchItemDto>();
  readonly cancelDelete = output<void>();

  @ViewChild('dialogEl') private dialogEl?: ElementRef<HTMLDialogElement>;
  private viewReady = false;
  private pendingItem: ScratchItemDto | null = null;

  ngAfterViewInit(): void {
    this.viewReady = true;
    this.syncDialogState();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['item'] && this.viewReady) {
      this.syncDialogState();
    }
  }

  private syncDialogState(): void {
    const dlg = this.dialogEl?.nativeElement;
    if (!dlg) return;
    if (this.item && !dlg.open) {
      this.pendingItem = this.item;
      dlg.showModal();
    } else if (!this.item && dlg.open) {
      dlg.close();
    }
  }

  onDialogClose(): void {
    const dlg = this.dialogEl?.nativeElement;
    if (!dlg) return;
    const action = dlg.returnValue;
    dlg.returnValue = '';
    const target = this.pendingItem;
    this.pendingItem = null;
    if (action === 'delete' && target) {
      this.confirmDelete.emit(target);
    } else {
      this.cancelDelete.emit();
    }
  }
}
