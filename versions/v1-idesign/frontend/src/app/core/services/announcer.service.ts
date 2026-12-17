import { Injectable, NgZone, OnDestroy, inject, signal } from '@angular/core';

export interface ToastItem {
  id: number;
  message: string;
}

@Injectable({ providedIn: 'root' })
export class AnnouncerService implements OnDestroy {
  private readonly ngZone = inject(NgZone);
  private nextToastId = 1;
  private politeTimer: ReturnType<typeof setTimeout> | null = null;
  private loadingTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly toastTimers = new Set<ReturnType<typeof setTimeout>>();
  private lastLoadingMsg = '';

  readonly politeMessage = signal('');
  readonly assertiveMessage = signal('');
  readonly loadingStatus = signal('');
  readonly toasts = signal<ToastItem[]>([]);

  announce(message: string, assertive = false): void {
    const target = assertive ? this.assertiveMessage : this.politeMessage;
    target.set('');
    if (!assertive && this.politeTimer) {
      clearTimeout(this.politeTimer);
    }
    this.ngZone.runOutsideAngular(() => {
      const timer = setTimeout(() => {
        this.ngZone.run(() => target.set(message));
      }, 45);
      if (!assertive) {
        this.politeTimer = timer;
      }
    });
  }

  announceLoading(active: boolean, text = 'Loading ScratchBoard items'): void {
    if (this.loadingTimer) {
      clearTimeout(this.loadingTimer);
      this.loadingTimer = null;
    }
    if (!active) {
      this.loadingStatus.set('');
      return;
    }
    let next = text;
    if (next === this.lastLoadingMsg) {
      next += '\u00A0';
    }
    this.lastLoadingMsg = next;
    this.ngZone.runOutsideAngular(() => {
      this.loadingTimer = setTimeout(() => {
        this.ngZone.run(() => this.loadingStatus.set(next));
      }, 80);
    });
  }

  showToast(message: string, durationMs = 4200): void {
    const id = this.nextToastId++;
    this.toasts.update((list) => [...list.slice(-3), { id, message }]);
    this.ngZone.runOutsideAngular(() => {
      const timer = setTimeout(() => {
        this.toastTimers.delete(timer);
        this.ngZone.run(() => this.dismissToast(id));
      }, durationMs);
      this.toastTimers.add(timer);
    });
  }

  dismissToast(id: number): void {
    this.toasts.update((list) => list.filter((t) => t.id !== id));
  }

  ngOnDestroy(): void {
    if (this.politeTimer) clearTimeout(this.politeTimer);
    if (this.loadingTimer) clearTimeout(this.loadingTimer);
    for (const timer of this.toastTimers) {
      clearTimeout(timer);
    }
    this.toastTimers.clear();
  }
}
