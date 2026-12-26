import { Component, computed, effect, input, output, signal } from '@angular/core';

export const TOAST_MS = 5000;

export type ToastTone = 'success' | 'notice';

@Component({
  selector: 'app-toast',
  templateUrl: './toast.html',
  styleUrl: './toast.css',
})
export class Toast {
  readonly message = input('');
  readonly tone = input<ToastTone>('success');
  readonly dismissed = output<void>();

  private readonly hovered = signal(false);
  private readonly focused = signal(false);
  private readonly paused = computed(() => this.hovered() || this.focused());

  constructor() {
    let shown = '';
    let remaining = TOAST_MS;

    effect((onCleanup) => {
      const message = this.message();
      if (message !== shown) {
        shown = message;
        remaining = TOAST_MS;
      }
      if (message === '' || this.paused()) {
        return;
      }
      const started = Date.now();
      const timer = setTimeout(() => this.close(), remaining);
      onCleanup(() => {
        clearTimeout(timer);
        remaining -= Date.now() - started;
      });
    });
  }

  setHovered(value: boolean): void {
    this.hovered.set(value);
  }

  setFocused(value: boolean): void {
    this.focused.set(value);
  }

  close(): void {
    // The button and box go away without firing mouseleave or focusout.
    this.hovered.set(false);
    this.focused.set(false);
    this.dismissed.emit();
  }
}
