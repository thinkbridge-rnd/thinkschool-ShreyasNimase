import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { EMPTY, catchError, map, of, switchMap } from 'rxjs';

import { Auth } from '../../../core/auth/auth';
import { toAppError } from '../../../core/errors/app-error';
import { scrollAreaOf } from '../../../shared/ui/scroll-area';
import { Toast, ToastTone } from '../../../shared/ui/toast/toast';
import { parseUtc } from '../data/parse-utc';
import { Quote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';
import { QuotesStore } from '../data/quotes-store';

export type DetailState =
  | { status: 'invalid'; message: string }
  | { status: 'loading'; preview: Quote | null }
  | { status: 'success'; quote: Quote }
  | { status: 'notFound'; message: string }
  | { status: 'error'; message: string };

interface DetailResult {
  id: number;
  attempt: number;
  state: DetailState;
}

interface Deletion {
  id: number;
  deleting: boolean;
  error: string;
}

// The API's quote id is a C# int.
const MAX_QUOTE_ID = 2_147_483_647;

const INVALID: DetailState = {
  status: 'invalid',
  message: "That quote link isn't valid. Go back to the quotes and pick one from the list.",
};

// A 404 (missing or soft-deleted quote) is final, so it gets no Try again.
function toErrorState(error: unknown): DetailState {
  const { kind, message } = toAppError(error);
  return { status: kind === 'notFound' ? 'notFound' : 'error', message };
}

export function parseQuoteId(raw: string): number | null {
  if (!/^[1-9]\d*$/.test(raw)) {
    return null;
  }
  const id = Number(raw);
  return id <= MAX_QUOTE_ID ? id : null;
}

@Component({
  selector: 'app-quote-detail',
  imports: [DatePipe, RouterLink, Toast],
  templateUrl: './quote-detail.html',
  styleUrl: './quote-detail.css',
})
export class QuoteDetail {
  private readonly api = inject(QuotesApi);
  private readonly store = inject(QuotesStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  protected readonly auth = inject(Auth);
  private destroyed = false;

  readonly quoteId = input.required<string>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly deleteButton = viewChild<ElementRef<HTMLButtonElement>>('deleteButton');
  private readonly cancelButton = viewChild<ElementRef<HTMLButtonElement>>('cancelButton');

  readonly id = computed(() => parseQuoteId(this.quoteId()));

  readonly notice = signal('');
  readonly noticeTone = signal<ToastTone>('success');

  private readonly attempt = signal(0);

  private readonly request = computed(() => ({ id: this.id(), attempt: this.attempt() }));

  // catchError is on the inner stream, so one failure doesn't end later requests.
  private readonly result = toSignal(
    toObservable(this.request).pipe(
      switchMap(({ id, attempt }) => {
        if (id === null) {
          return EMPTY;
        }
        return this.api.getQuote(id).pipe(
          map((quote): DetailResult => ({ id, attempt, state: { status: 'success', quote } })),
          catchError((error: unknown) =>
            of<DetailResult>({ id, attempt, state: toErrorState(error) }),
          ),
        );
      }),
    ),
  );

  readonly state = computed<DetailState>(() => {
    const id = this.id();
    if (id === null) {
      return INVALID;
    }
    const result = this.result();
    // A result for another id or attempt counts as loading, so old data never shows.
    if (result?.id === id && result.attempt === this.attempt()) {
      return result.state;
    }
    // The list store's copy gives the view transition a card to morph into.
    return { status: 'loading', preview: this.store.quotes().find((q) => q.id === id) ?? null };
  });

  readonly status = computed(() => this.state().status);

  readonly quote = computed(() => {
    const state = this.state();
    return state.status === 'success' ? state.quote : null;
  });

  readonly shown = computed(() => {
    const state = this.state();
    if (state.status === 'success') {
      return state.quote;
    }
    return state.status === 'loading' ? state.preview : null;
  });

  readonly errorMessage = computed(() => {
    const state = this.state();
    return state.status === 'error' || state.status === 'notFound' || state.status === 'invalid'
      ? state.message
      : '';
  });

  readonly createdAt = computed(() => {
    const quote = this.quote();
    return quote === null ? null : parseUtc(quote.createdAtUtc);
  });

  private readonly pendingDeletion = signal<Deletion | null>(null);

  // Belongs to one quote, so it never shows on another.
  readonly deletion = computed(() => {
    const deletion = this.pendingDeletion();
    return deletion?.id === this.id() ? deletion : null;
  });

  // Errors are announced by their own role="alert", so they are not repeated here.
  readonly statusText = computed(() => {
    switch (this.status()) {
      case 'loading':
        return 'Loading quote…';
      case 'success':
        return this.deletion()?.deleting ? 'Deleting quote…' : 'Quote loaded';
      default:
        return '';
    }
  });

  constructor() {
    const title = inject(Title);
    inject(DestroyRef).onDestroy(() => (this.destroyed = true));
    effect(() => {
      const quote = this.quote();
      title.setTitle(quote ? `Quote by ${quote.author}` : 'Quote');
    });

    afterNextRender(() => {
      const area = scrollAreaOf(this.host.nativeElement);
      if (area !== null) {
        area.scrollTop = 0;
      }
      this.heading().nativeElement.focus();
    });
  }

  retry(): void {
    this.attempt.update((n) => n + 1);
  }

  askDelete(id: number): void {
    this.pendingDeletion.set({ id, deleting: false, error: '' });
    this.focusAfterRender(this.cancelButton);
  }

  cancelDelete(): void {
    if (this.deletion()?.deleting) {
      return;
    }
    this.pendingDeletion.set(null);
    this.focusAfterRender(this.deleteButton);
  }

  confirmDelete(): void {
    const deletion = this.deletion();
    if (deletion === null || deletion.deleting) {
      return;
    }
    const { id } = deletion;
    this.pendingDeletion.set({ id, deleting: true, error: '' });
    // Not tied to the component: the list must be updated even if the page is left.
    this.api.delete(id).subscribe({
      next: () => this.afterDelete(id),
      error: (error: unknown) => {
        const { kind, message } = toAppError(error);
        // Already gone is the result the user asked for.
        if (kind === 'notFound') {
          this.afterDelete(id);
          return;
        }
        if (this.pendingDeletion()?.id !== id) {
          return;
        }
        this.pendingDeletion.set({
          id,
          deleting: false,
          error: kind === 'forbidden' ? 'You can only delete quotes you added.' : message,
        });
      },
    });
  }

  private afterDelete(id: number): void {
    if (this.destroyed) {
      // The list may already be on screen, and invalidate() alone would leave it blank.
      this.store.load();
      return;
    }
    this.store.invalidate();
    if (this.id() === id) {
      this.store.showNotice('Quote deleted.');
      void this.router.navigate(['/']);
    }
  }

  private focusAfterRender(button: () => ElementRef<HTMLButtonElement> | undefined): void {
    afterNextRender(() => button()?.nativeElement.focus(), { injector: this.injector });
  }

  async copy(quote: Quote): Promise<void> {
    try {
      await navigator.clipboard.writeText(`“${quote.text}” — ${quote.author}`);
      this.noticeTone.set('success');
      this.notice.set('Quote copied.');
    } catch {
      this.noticeTone.set('notice');
      this.notice.set("Couldn't copy the quote. Select the text and copy it instead.");
    }
  }
}
