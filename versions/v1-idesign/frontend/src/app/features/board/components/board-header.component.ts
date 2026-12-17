import { ChangeDetectionStrategy, Component, ElementRef, ViewChild, input, output } from '@angular/core';
import { ThemeMode } from '../board-state.service';

@Component({
  selector: 'app-board-header',
  standalone: true,
  template: `
    <header class="app-header">
      <div class="brand">
        <div class="brand-mark" aria-hidden="true">
          <svg
            width="20"
            height="20"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2.2"
            stroke-linecap="round"
            stroke-linejoin="round"
          >
            <rect x="4" y="3" width="16" height="18" rx="3"></rect>
            <path d="M8 8h8M8 12h6M8 16h4"></path>
          </svg>
        </div>
        <div class="brand-text">
          <h1 class="brand-title">ScratchBoard</h1>
          <span class="arch-tag">v1-idesign</span>
        </div>
      </div>

      <div class="header-actions">
        <button
          type="button"
          class="health-pill"
          [class.is-error]="healthError()"
          (click)="checkHealth.emit()"
          title="Check API & SQLite storage health"
        >
          <span class="health-dot" aria-hidden="true"></span>
          <span>{{ healthError() ? 'API Degraded' : 'API Healthy' }}</span>
        </button>

        <button
          type="button"
          class="btn btn-ghost"
          [attr.aria-pressed]="theme() === 'dark'"
          (click)="toggleTheme.emit()"
        >
          {{ theme() === 'dark' ? 'Light Theme' : 'Dark Theme' }}
        </button>

        <button
          #guideToggleBtn
          type="button"
          class="btn btn-ghost"
          id="guide-toggle-btn"
          [attr.aria-expanded]="guideOpen()"
          aria-controls="guide-notes-panel"
          (click)="toggleGuide.emit()"
        >
          <span aria-hidden="true">?</span>
          <span>Guide Notes</span>
        </button>

        <button type="button" class="btn btn-primary" id="new-item-btn" (click)="newItem.emit()">
          <span aria-hidden="true">+</span>
          <span>New Item</span>
          <kbd class="kbd-hint">N</kbd>
        </button>
      </div>
    </header>

    <section
      class="guide-drawer"
      id="guide-notes-panel"
      aria-label="Workspace design and usage notes"
      [hidden]="!guideOpen()"
    >
      <div class="guide-drawer-head">
        <h2 class="guide-drawer-title">ScratchBoard v1-idesign — Ergonomics &amp; Contract Notes</h2>
        <button
          type="button"
          class="btn btn-ghost"
          aria-label="Close guide notes"
          (click)="onCloseGuide()"
        >
          Close
        </button>
      </div>
      <ul class="guide-grid">
        <li class="guide-card">
          <strong>3-Tier Foldable &amp; Desktop</strong>
          <p>
            &lt;640px uses single-screen 100dvh tabs + bottom sheet; 640–1020px splits 1fr/1fr
            across horizontal viewport segments; &ge;1021px shows 3-col studio.
          </p>
        </li>
        <li class="guide-card">
          <strong>Canonical DTO Constraints</strong>
          <p>
            Title 1–120 chars, Description &le;2000, Category &le;32, max 10 Tags (1–24 chars).
            Optimistic concurrency tracked via integer <code>version</code>.
          </p>
        </li>
        <li class="guide-card">
          <strong>Desktop Keyboard Shortcuts</strong>
          <p>
            <kbd>N</kbd> New item · <kbd>/</kbd> Focus search · <kbd>&uarr;</kbd>/<kbd>&darr;</kbd>
            Move selection · <kbd>Esc</kbd> Close dialog.
          </p>
        </li>
      </ul>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BoardHeaderComponent {
  readonly healthError = input.required<boolean>();
  readonly theme = input.required<ThemeMode>();
  readonly guideOpen = input.required<boolean>();

  readonly checkHealth = output<void>();
  readonly toggleTheme = output<void>();
  readonly toggleGuide = output<void>();
  readonly closeGuide = output<void>();
  readonly newItem = output<void>();

  @ViewChild('guideToggleBtn') private guideToggleBtn?: ElementRef<HTMLButtonElement>;

  onCloseGuide(): void {
    this.closeGuide.emit();
    this.guideToggleBtn?.nativeElement.focus();
  }
}
