import { DatePipe } from '@angular/common';
import {
  Component,
  ElementRef,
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
import { RouterLink } from '@angular/router';
import { EMPTY, catchError, map, of, switchMap } from 'rxjs';

import { toAppError } from '../../../core/errors/app-error';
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

// The API sends the "Z" today; a zone-less value would be read as local time, so assume UTC.
export function parseUtc(value: string): Date {
  const hasZone = /(Z|[+-]\d{2}:?\d{2})$/i.test(value);
  return new Date(hasZone ? value : `${value}Z`);
}

@Component({
  selector: 'app-quote-detail',
  imports: [DatePipe, RouterLink],
  templateUrl: './quote-detail.html',
  styleUrl: './quote-detail.css',
})
export class QuoteDetail {
  private readonly api = inject(QuotesApi);
  private readonly store = inject(QuotesStore);

  readonly quoteId = input.required<string>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly id = computed(() => parseQuoteId(this.quoteId()));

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

  // Errors are announced by their own role="alert", so they are not repeated here.
  readonly statusText = computed(() => {
    switch (this.status()) {
      case 'loading':
        return 'Loading quote…';
      case 'success':
        return 'Quote loaded';
      default:
        return '';
    }
  });

  constructor() {
    const title = inject(Title);
    effect(() => {
      const quote = this.quote();
      title.setTitle(quote ? `Quote by ${quote.author}` : 'Quote');
    });

    afterNextRender(() => this.heading().nativeElement.focus());
  }

  retry(): void {
    this.attempt.update((n) => n + 1);
  }
}
