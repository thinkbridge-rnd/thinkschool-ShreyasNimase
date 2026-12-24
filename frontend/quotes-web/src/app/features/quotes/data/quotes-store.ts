import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';

import { toAppError } from '../../../core/errors/app-error';
import { Quote } from './quote.model';
import { QuotesApi } from './quotes-api';

export type LoadStatus = 'idle' | 'loading' | 'error' | 'success';

const PAGE_SIZE = 20;

@Injectable({ providedIn: 'root' })
export class QuotesStore {
  private readonly api = inject(QuotesApi);

  private request?: Subscription;
  private moreRequest?: Subscription;
  private page = 1;
  private scrollTop = 0;
  private notice = '';

  private readonly _quotes = signal<Quote[]>([]);
  private readonly _query = signal('');
  private readonly _status = signal<LoadStatus>('idle');
  private readonly _loadError = signal('');
  private readonly _hasMore = signal(false);
  private readonly _loadingMore = signal(false);
  private readonly _moreError = signal('');
  private readonly _lastOpenedId = signal<number | null>(null);

  readonly quotes = this._quotes.asReadonly();
  readonly query = this._query.asReadonly();
  readonly status = this._status.asReadonly();
  readonly loadError = this._loadError.asReadonly();
  readonly hasMore = this._hasMore.asReadonly();
  readonly loadingMore = this._loadingMore.asReadonly();
  readonly moreError = this._moreError.asReadonly();
  readonly lastOpenedId = this._lastOpenedId.asReadonly();

  readonly visibleQuotes = computed(() => {
    const term = this._query().trim().toLowerCase();
    if (term === '') {
      return this._quotes();
    }
    return this._quotes().filter(
      (q) => q.author.toLowerCase().includes(term) || q.text.toLowerCase().includes(term),
    );
  });

  ensureLoaded(): void {
    if (this._status() === 'loading' || this._status() === 'success') {
      return;
    }
    this.load();
  }

  load(): void {
    this.cancelRequests();
    this._status.set('loading');
    this.request = this.api.getPage(1, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = 1;
        this._hasMore.set(quotes.length === PAGE_SIZE);
        this._quotes.set(quotes);
        this._status.set('success');
      },
      error: (error: unknown) => {
        this._loadError.set(toAppError(error).message);
        this._status.set('error');
      },
    });
  }

  loadMore(): void {
    if (this._status() !== 'success' || this._loadingMore() || !this._hasMore()) {
      return;
    }
    const nextPage = this.page + 1;
    this._loadingMore.set(true);
    this._moreError.set('');
    this.moreRequest = this.api.getPage(nextPage, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = nextPage;
        this._hasMore.set(quotes.length === PAGE_SIZE);
        const known = new Set(this._quotes().map((q) => q.id));
        this._quotes.update((current) => [...current, ...quotes.filter((q) => !known.has(q.id))]);
        this._loadingMore.set(false);
      },
      error: (error: unknown) => {
        this._loadingMore.set(false);
        this._moreError.set(toAppError(error).message);
      },
    });
  }

  invalidate(): void {
    this.cancelRequests();
    this._status.set('idle');
  }

  setQuery(value: string): void {
    this._query.set(value);
  }

  clearQuery(): void {
    this._query.set('');
  }

  markOpened(id: number): void {
    this._lastOpenedId.set(id);
  }

  saveScroll(top: number): void {
    this.scrollTop = top;
  }

  /** Returns the saved list scroll position once, so a later refresh starts at the top. */
  takeScroll(): number {
    const top = this.scrollTop;
    this.scrollTop = 0;
    return top;
  }

  showNotice(text: string): void {
    this.notice = text;
  }

  /** Returns the notice once, so Back or a later visit does not show it again. */
  takeNotice(): string {
    const text = this.notice;
    this.notice = '';
    return text;
  }

  private cancelRequests(): void {
    this.request?.unsubscribe();
    this.moreRequest?.unsubscribe();
    this._loadingMore.set(false);
    this._moreError.set('');
  }
}
