import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, map, of, switchMap } from 'rxjs';

import { toAppError } from '../../../core/errors/app-error';
import { Quote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';

export type DetailState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'success'; quote: Quote }
  | { status: 'notFound'; message: string }
  | { status: 'error'; message: string };

/** An outcome tagged with the request it answers, so it can never be shown for another one. */
interface DetailResult {
  id: number;
  attempt: number;
  state: DetailState;
}

const IDLE: DetailState = { status: 'idle' };
const LOADING: DetailState = { status: 'loading' };

/** The API answers 404 for a missing or soft-deleted quote, and retrying that can't help. */
function toErrorState(error: unknown): DetailState {
  const { kind, message } = toAppError(error);
  return { status: kind === 'notFound' ? 'notFound' : 'error', message };
}

/**
 * The API sends createdAtUtc as UTC but without a "Z" (e.g. "2026-12-21T04:42:35.5394131"), and
 * the browser would read that as local time. Add the "Z" when there is no zone, so the instant
 * is right in every time zone. A value that already has "Z" or an offset is left alone.
 */
export function parseUtc(value: string): Date {
  const hasZone = /(Z|[+-]\d{2}:?\d{2})$/i.test(value);
  return new Date(hasZone ? value : `${value}Z`);
}

@Component({
  selector: 'app-quote-detail',
  imports: [DatePipe],
  templateUrl: './quote-detail.html',
  styleUrl: './quote-detail.css',
})
export class QuoteDetail {
  private readonly api = inject(QuotesApi);

  /** The selected quote id, or null when nothing is selected. */
  readonly quoteId = input<number | null>(null);

  /** Bumped by Try again to re-run the request for the same id. */
  private readonly attempt = signal(0);

  private readonly request = computed(() => ({ id: this.quoteId(), attempt: this.attempt() }));

  /**
   * switchMap unsubscribes the previous inner request when a new id arrives, which cancels the
   * HTTP call. catchError sits on the INNER stream: a failure becomes a value, so the outer
   * stream stays alive and later selections still work.
   */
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

  /**
   * Derived from the current id, not just the last response: if the stored result belongs to a
   * different id (or an older attempt) we are loading, so old data can't show under a new
   * selection, not even for the moment before the new request starts.
   */
  readonly state = computed<DetailState>(() => {
    const id = this.quoteId();
    if (id === null) {
      return IDLE;
    }
    const result = this.result();
    const current = result?.id === id && result.attempt === this.attempt();
    return current && result ? result.state : LOADING;
  });

  readonly status = computed(() => this.state().status);

  readonly quote = computed(() => {
    const state = this.state();
    return state.status === 'success' ? state.quote : null;
  });

  readonly errorMessage = computed(() => {
    const state = this.state();
    return state.status === 'error' || state.status === 'notFound' ? state.message : '';
  });

  /** The created instant of the shown quote, or null when none is shown. */
  readonly createdAt = computed(() => {
    const quote = this.quote();
    return quote === null ? null : parseUtc(quote.createdAtUtc);
  });

  /** Text of the always-present role="status" element. Errors are announced by role="alert". */
  readonly statusText = computed(() => {
    switch (this.status()) {
      case 'idle':
        return 'Select a quote';
      case 'loading':
        return 'Loading quote…';
      case 'success':
        return 'Quote loaded';
      default:
        return '';
    }
  });

  /** Only "Select a quote" and "Loading" are meant to be seen; "Quote loaded" is for screen readers. */
  readonly statusVisible = computed(() => this.status() === 'idle' || this.status() === 'loading');

  retry(): void {
    this.attempt.update((n) => n + 1);
  }
}
