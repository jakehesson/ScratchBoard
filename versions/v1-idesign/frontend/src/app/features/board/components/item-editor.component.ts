import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  ViewChild,
  computed,
  effect,
  inject,
  input,
  output,
  signal
} from '@angular/core';
import {
  ApiError,
  CreateScratchItemRequest,
  ItemPriority,
  ItemStatus,
  ScratchItemDto,
  UpdateScratchItemRequest
} from '../../../core/models/scratch-item.models';
import { AnnouncerService } from '../../../core/services/announcer.service';
import { formatUtcShort } from '../../../shared/utils/time-format';
import { EditorMode } from '../board-state.service';

const DEFAULT_CATEGORIES = ['Architecture', 'Backend', 'Frontend', 'Database', 'DevOps', 'UX'];

@Component({
  selector: 'app-item-editor',
  standalone: true,
  template: `
    <div class="editor-header">
      <div class="editor-title-group">
        <button
          type="button"
          class="btn btn-ghost mobile-back-btn"
          (click)="backToBoard.emit()"
        >
          <span aria-hidden="true">&larr;</span>
          <span>Board</span>
        </button>
        <h2 class="editor-heading">
          {{ mode() === 'create' ? 'Create New Item' : 'Inspect & Edit Item' }}
        </h2>
        <button
          type="button"
          class="btn-toggletip"
          [attr.aria-expanded]="tipOpen()"
          aria-controls="tip-editor"
          aria-label="Editor validation help"
          (click)="tipOpen.set(!tipOpen())"
        >
          ?
        </button>
      </div>
      <span class="arch-tag">
        {{ mode() === 'create' ? 'Draft' : selectedItem() ? 'v' + selectedItem()!.version : '—' }}
      </span>
    </div>

    @if (loading() && !selectedItem() && mode() !== 'create') {
      <div class="editor-body skeleton" aria-busy="true" inert aria-hidden="true">
        <div class="skel-bar" style="inline-size:100%;block-size:40px;border-radius:10px;"></div>
        <div class="skel-bar title" style="inline-size:82%;margin-top:0.5rem;"></div>
        <div class="skel-row">
          <div class="skel-bar" style="inline-size:48%;block-size:38px;"></div>
          <div class="skel-bar" style="inline-size:48%;block-size:38px;"></div>
        </div>
        <div class="skel-bar" style="inline-size:100%;block-size:120px;border-radius:8px;"></div>
      </div>
    } @else if (mode() === 'edit' && !selectedItem()) {
      <div class="editor-body">
        <div class="empty-state" style="margin-block:auto;">
          <h2>No item selected</h2>
          <p>Select an item from the board or start drafting a new ScratchBoard entry.</p>
          <button type="button" class="btn btn-primary" (click)="newItem.emit()">+ New Item</button>
        </div>
      </div>
    } @else {
      <form class="editor-form" novalidate (submit)="onSubmit($event)">
        <div class="editor-body">
          @if (tipOpen()) {
            <div class="section-toggletip" id="tip-editor">
              Changes validate on blur/submit. <code>PUT</code> &amp; <code>PATCH</code> support
              optional <code>version</code> for 409 optimistic concurrency checks.
            </div>
          }

          <!-- Quick 3-State Workflow Status Switcher -->
          <div class="field">
            <span class="field-group-label">Workflow Status</span>
            <div class="status-segment" role="group" aria-label="Quick workflow status">
              <button
                type="button"
                class="seg-btn"
                [attr.aria-pressed]="draftStatus() === 'open'"
                [disabled]="saving()"
                (click)="onSelectStatus('open')"
              >
                <span aria-hidden="true">&#9675;</span> Open
              </button>
              <button
                type="button"
                class="seg-btn"
                [attr.aria-pressed]="draftStatus() === 'in_progress'"
                [disabled]="saving()"
                (click)="onSelectStatus('in_progress')"
              >
                <span aria-hidden="true">&#9680;</span> In Progress
              </button>
              <button
                type="button"
                class="seg-btn"
                [attr.aria-pressed]="draftStatus() === 'done'"
                [disabled]="saving()"
                (click)="onSelectStatus('done')"
              >
                <span aria-hidden="true">&#10003;</span> Done
              </button>
            </div>
          </div>

          <!-- Title -->
          <div class="field">
            <div class="field-label-row">
              <label for="field-title">
                Title <span aria-hidden="true" style="color:var(--danger-ink)">*</span>
              </label>
              <span class="char-count">{{ draftTitle().length }} / 120</span>
            </div>
            <span class="field-hint" id="title-hint">
              Required, 1–120 characters. Trimmed automatically on save.
            </span>
            <input
              #titleInputEl
              id="field-title"
              name="title"
              class="field-input"
              [class.user-invalid-fallback]="showTitleError()"
              type="text"
              required
              minlength="1"
              maxlength="120"
              [value]="draftTitle()"
              [attr.aria-invalid]="showTitleError() ? 'true' : 'false'"
              [attr.aria-describedby]="showTitleError() ? 'title-hint title-error' : 'title-hint'"
              (input)="onTitleInput($event)"
              (blur)="onTitleBlur()"
              placeholder="e.g., Wire SQLite WAL mode in ResourceAccess"
            />
            <div id="title-error" class="error-msg" [class.is-visible]="showTitleError()">
              <span role="img" aria-label="Error">&#9888;</span>
              <span>{{ titleErrorMessage() }}</span>
            </div>
          </div>

          <!-- Priority & Category -->
          <div class="form-grid-2">
            <div class="field">
              <label for="field-priority">Priority</label>
              <select
                id="field-priority"
                name="priority"
                class="field-select"
                [value]="draftPriority()"
                (change)="onPriorityChange($event)"
              >
                <option value="high">High</option>
                <option value="medium">Medium</option>
                <option value="low">Low</option>
              </select>
            </div>

            <div class="field">
              <div class="field-label-row">
                <label for="field-category">Category</label>
                <span class="char-count">{{ draftCategory().length }} / 32</span>
              </div>
              <input
                #categoryInputEl
                id="field-category"
                name="category"
                class="field-input"
                [class.user-invalid-fallback]="showCategoryError()"
                type="text"
                maxlength="32"
                list="category-suggestions"
                [value]="draftCategory()"
                [attr.aria-invalid]="showCategoryError() ? 'true' : 'false'"
                [attr.aria-describedby]="showCategoryError() ? 'category-error' : null"
                (input)="onCategoryInput($event)"
                (blur)="onCategoryBlur()"
                placeholder="e.g., Architecture"
              />
              <datalist id="category-suggestions">
                @for (cat of categorySuggestions(); track cat) {
                  <option [value]="cat"></option>
                }
              </datalist>
              <div id="category-error" class="error-msg" [class.is-visible]="showCategoryError()">
                <span role="img" aria-label="Error">&#9888;</span>
                <span>{{ categoryErrorMessage() }}</span>
              </div>
            </div>
          </div>

          <!-- Tags Editor -->
          <div class="field">
            <div class="field-label-row">
              <label for="field-tag-input">Tags</label>
              <span class="char-count">{{ draftTags().length }} / 10 tags</span>
            </div>
            <span class="field-hint" id="tags-hint">
              Optional, up to 10 tags (1–24 chars each, case-insensitive deduped). Press Enter or comma.
            </span>
            <div class="tag-input-row">
              <input
                id="field-tag-input"
                class="field-input"
                type="text"
                maxlength="24"
                [value]="draftTagInput()"
                [attr.aria-invalid]="tagError() ? 'true' : 'false'"
                [attr.aria-describedby]="tagError() ? 'tags-hint tag-error' : 'tags-hint'"
                (input)="onTagTextInput($event)"
                (keydown)="onTagKeydown($event)"
                placeholder="Add tag (e.g., sqlite, wal)…"
              />
              <button type="button" class="btn" (click)="addDraftTag()">Add</button>
            </div>
            <div id="tag-error" class="error-msg" [class.is-visible]="!!tagError()">
              <span role="img" aria-label="Error">&#9888;</span>
              <span>{{ tagError() }}</span>
            </div>
            <div class="tag-chips-list" aria-label="Current item tags">
              @for (tag of draftTags(); track tag; let idx = $index) {
                <span class="tag-chip-edit">
                  <span>#{{ tag }}</span>
                  <button
                    type="button"
                    class="tag-remove-btn"
                    [attr.aria-label]="'Remove tag ' + tag"
                    (click)="removeTag(idx)"
                  >
                    &times;
                  </button>
                </span>
              }
            </div>
          </div>

          <!-- Description -->
          <div class="field">
            <div class="field-label-row">
              <label for="field-description">Description</label>
              <span class="char-count">{{ draftDescription().length }} / 2000</span>
            </div>
            <span class="field-hint" id="desc-hint">
              Optional implementation notes, acceptance details, or context (&le; 2000 chars).
            </span>
            <textarea
              id="field-description"
              name="description"
              class="field-textarea"
              maxlength="2000"
              [value]="draftDescription()"
              [attr.aria-invalid]="serverFieldError('description') ? 'true' : 'false'"
              [attr.aria-describedby]="serverFieldError('description') ? 'desc-hint desc-error' : 'desc-hint'"
              (input)="onDescriptionInput($event)"
              placeholder="Capture notes, constraints, or links…"
            ></textarea>
            <div id="desc-error" class="error-msg" [class.is-visible]="!!serverFieldError('description')">
              <span role="img" aria-label="Error">&#9888;</span>
              <span>{{ serverFieldError('description') }}</span>
            </div>
          </div>

          <!-- Metadata Audit Readout -->
          @if (mode() === 'edit' && selectedItem(); as item) {
            <dl class="meta-dl">
              <div>
                <dt>Item ID</dt>
                <dd [title]="item.id">{{ item.id.slice(0, 8) }}&hellip;</dd>
              </div>
              <div>
                <dt>Version</dt>
                <dd>v{{ item.version }}</dd>
              </div>
              <div>
                <dt>Updated</dt>
                <dd>{{ formatUtc(item.updatedAt) }}</dd>
              </div>
              <div>
                <dt>Completed</dt>
                <dd>{{ item.completedAt ? formatUtc(item.completedAt) : '—' }}</dd>
              </div>
            </dl>
          }
        </div>

        <!-- Sticky Editor Footer Actions -->
        <div class="editor-footer">
          @if (mode() === 'edit' && selectedItem(); as item) {
            <button
              type="button"
              class="btn btn-danger-outline"
              [disabled]="saving()"
              (click)="deleteItem.emit(item)"
            >
              Delete
            </button>
          }
          <div class="editor-footer-actions">
            <button type="button" class="btn" [disabled]="saving()" (click)="onResetOrCancel()">
              {{ mode() === 'create' ? 'Cancel' : 'Reset' }}
            </button>
            <button type="submit" class="btn btn-primary" [disabled]="saving()">
              @if (saving()) {
                Saving…
              } @else {
                {{ mode() === 'create' ? 'Create Item' : 'Save Changes' }}
              }
            </button>
          </div>
        </div>
      </form>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ItemEditorComponent {
  private readonly announcer = inject(AnnouncerService);

  readonly mode = input.required<EditorMode>();
  readonly selectedItem = input.required<ScratchItemDto | null>();
  readonly categories = input.required<string[]>();
  readonly loading = input.required<boolean>();
  readonly saving = input.required<boolean>();
  readonly apiError = input<ApiError | null>(null);
  readonly syncRevision = input<number>(0);

  readonly backToBoard = output<void>();
  readonly newItem = output<void>();
  readonly cancelCreate = output<void>();
  readonly statusUpdate = output<{ item: ScratchItemDto; status: ItemStatus }>();
  readonly createSubmit = output<CreateScratchItemRequest>();
  readonly updateSubmit = output<{ id: string; payload: UpdateScratchItemRequest }>();
  readonly deleteItem = output<ScratchItemDto>();

  @ViewChild('titleInputEl') private titleInputEl?: ElementRef<HTMLInputElement>;
  @ViewChild('categoryInputEl') private categoryInputEl?: ElementRef<HTMLInputElement>;

  readonly tipOpen = signal(false);
  readonly draftStatus = signal<ItemStatus>('open');
  readonly draftTitle = signal('');
  readonly draftPriority = signal<ItemPriority>('medium');
  readonly draftCategory = signal('');
  readonly draftTags = signal<string[]>([]);
  readonly draftTagInput = signal('');
  readonly draftDescription = signal('');

  readonly titleInteracted = signal(false);
  readonly categoryInteracted = signal(false);
  readonly tagError = signal<string | null>(null);

  readonly categorySuggestions = computed(() => {
    const merged = new Set<string>(DEFAULT_CATEGORIES);
    for (const c of this.categories()) {
      merged.add(c);
    }
    return [...merged].sort((a, b) => a.localeCompare(b));
  });

  readonly showTitleError = computed(() => {
    if (this.serverFieldError('title')) return true;
    if (!this.titleInteracted()) return false;
    const len = this.draftTitle().trim().length;
    return len < 1 || len > 120;
  });

  readonly titleErrorMessage = computed(() => {
    return (
      this.serverFieldError('title') ??
      'Please enter a non-empty title (1–120 characters).'
    );
  });

  readonly showCategoryError = computed(() => {
    if (this.serverFieldError('category')) return true;
    if (!this.categoryInteracted()) return false;
    return this.draftCategory().trim().length > 32;
  });

  readonly categoryErrorMessage = computed(() => {
    return this.serverFieldError('category') ?? 'Category must be 32 characters or fewer.';
  });

  private lastMode: EditorMode | null = null;
  private lastItemId: string | null = null;
  private lastSyncRevision = -1;
  private lastServerStatus: ItemStatus | null = null;
  private pendingStatusTarget: ItemStatus | null = null;

  constructor() {
    effect(() => {
      const m = this.mode();
      const item = this.selectedItem();
      const rev = this.syncRevision();
      const isSaving = this.saving();
      const itemId = item?.id ?? null;

      if (m !== this.lastMode || itemId !== this.lastItemId || rev !== this.lastSyncRevision) {
        this.lastMode = m;
        this.lastItemId = itemId;
        this.lastSyncRevision = rev;
        this.syncFromProps(m, item);
        return;
      }

      if (m === 'edit' && item && !isSaving) {
        if (this.pendingStatusTarget !== null) {
          this.draftStatus.set(item.status);
          this.pendingStatusTarget = null;
          this.lastServerStatus = item.status;
        } else if (item.status !== this.lastServerStatus) {
          this.draftStatus.set(item.status);
          this.lastServerStatus = item.status;
        }
      }
    });
  }

  focusTitle(): void {
    setTimeout(() => this.titleInputEl?.nativeElement.focus(), 0);
  }

  serverFieldError(field: string): string | null {
    const err = this.apiError();
    if (!err?.isValidation) return null;
    const messages = err.fieldErrors[field.toLowerCase()];
    return messages && messages.length > 0 ? messages[0] : null;
  }

  private syncFromProps(mode: EditorMode, item: ScratchItemDto | null): void {
    this.titleInteracted.set(false);
    this.categoryInteracted.set(false);
    this.tagError.set(null);
    this.draftTagInput.set('');

    this.pendingStatusTarget = null;
    this.lastServerStatus = mode === 'edit' ? (item?.status ?? null) : null;

    if (mode === 'create') {
      this.draftStatus.set('open');
      this.draftTitle.set('');
      this.draftPriority.set('medium');
      this.draftCategory.set('');
      this.draftTags.set([]);
      this.draftDescription.set('');
    } else if (item) {
      this.draftStatus.set(item.status);
      this.draftTitle.set(item.title);
      this.draftPriority.set(item.priority);
      this.draftCategory.set(item.category ?? '');
      this.draftTags.set([...(item.tags ?? [])]);
      this.draftDescription.set(item.description ?? '');
    }
  }

  onSelectStatus(status: ItemStatus): void {
    const item = this.selectedItem();
    if (this.mode() === 'create') {
      this.draftStatus.set(status);
      return;
    }
    if (this.mode() === 'edit' && item && item.status !== status) {
      this.pendingStatusTarget = status;
      this.draftStatus.set(status);
      this.statusUpdate.emit({ item, status });
    }
  }

  onTitleInput(event: Event): void {
    this.draftTitle.set((event.target as HTMLInputElement).value);
  }

  onTitleBlur(): void {
    this.titleInteracted.set(true);
    if (this.showTitleError()) {
      this.announcer.announce(`Title: ${this.titleErrorMessage()}`);
    }
  }

  onPriorityChange(event: Event): void {
    this.draftPriority.set((event.target as HTMLSelectElement).value as ItemPriority);
  }

  onCategoryInput(event: Event): void {
    this.draftCategory.set((event.target as HTMLInputElement).value);
  }

  onCategoryBlur(): void {
    this.categoryInteracted.set(true);
    if (this.showCategoryError()) {
      this.announcer.announce(`Category: ${this.categoryErrorMessage()}`);
    }
  }

  onTagTextInput(event: Event): void {
    this.draftTagInput.set((event.target as HTMLInputElement).value);
    if (this.tagError()) {
      this.tagError.set(null);
    }
  }

  onTagKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      this.addDraftTag();
    }
  }

  addDraftTag(): void {
    const raw = this.draftTagInput().trim().replace(/^#+/, '');
    if (!raw) return;
    if (raw.length > 24) {
      this.tagError.set('Each tag must be 1–24 characters.');
      return;
    }
    if (this.draftTags().length >= 10) {
      this.tagError.set('Maximum of 10 tags per item.');
      return;
    }
    if (this.draftTags().some((t) => t.toLowerCase() === raw.toLowerCase())) {
      this.tagError.set(`Tag "${raw}" is already added.`);
      return;
    }
    this.tagError.set(null);
    this.draftTags.update((tags) => [...tags, raw]);
    this.draftTagInput.set('');
  }

  removeTag(index: number): void {
    this.tagError.set(null);
    this.draftTags.update((tags) => tags.filter((_, i) => i !== index));
  }

  onDescriptionInput(event: Event): void {
    this.draftDescription.set((event.target as HTMLTextAreaElement).value);
  }

  onResetOrCancel(): void {
    if (this.mode() === 'create') {
      this.cancelCreate.emit();
    } else {
      this.syncFromProps('edit', this.selectedItem());
      this.announcer.showToast('Reverted unsaved editor changes');
    }
  }

  onSubmit(event: Event): void {
    event.preventDefault();
    this.titleInteracted.set(true);
    this.categoryInteracted.set(true);

    const trimmedTitle = this.draftTitle().trim();
    const trimmedCategory = this.draftCategory().trim();

    if (trimmedTitle.length < 1 || trimmedTitle.length > 120) {
      this.titleInputEl?.nativeElement.focus();
      return;
    }
    if (trimmedCategory.length > 32) {
      this.categoryInputEl?.nativeElement.focus();
      return;
    }

    const trimmedDesc = this.draftDescription().trim();
    const description = trimmedDesc.length > 0 ? trimmedDesc : null;
    const category = trimmedCategory.length > 0 ? trimmedCategory : null;

    if (this.mode() === 'create') {
      this.createSubmit.emit({
        title: trimmedTitle,
        description,
        status: this.draftStatus(),
        priority: this.draftPriority(),
        category,
        tags: [...this.draftTags()]
      });
    } else {
      const item = this.selectedItem();
      if (!item) return;
      this.updateSubmit.emit({
        id: item.id,
        payload: {
          title: trimmedTitle,
          description,
          status: this.draftStatus(),
          priority: this.draftPriority(),
          category,
          tags: [...this.draftTags()],
          version: item.version
        }
      });
    }
  }

  formatUtc(iso: string | null): string {
    return formatUtcShort(iso);
  }
}
