import { DestroyRef, Injectable, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';

import { Auth } from '../../../core/auth/auth';
import { toAppError } from '../../../core/errors/app-error';
import { Quote } from './quote.model';
import { QuotesApi } from './quotes-api';

export type LoadStatus = 'idle' | 'loading' | 'error' | 'success';

const PAGE_SIZE = 12;
const SEARCH_DELAY_MS = 300;

@Injectable({ providedIn: 'root' })
export class QuotesStore {
  private readonly api = inject(QuotesApi);
  private readonly auth = inject(Auth);

  private request?: Subscription;
  private moreRequest?: Subscription;
  private searchTimer?: ReturnType<typeof setTimeout>;
  private page = 1;
  private scrollTop = 0;
  private notice = '';

  private readonly _quotes = signal<Quote[]>([]);
  private readonly _mine = signal(false);
  private readonly _query = signal('');
  private readonly _term = signal('');
  private readonly _total = signal(0);
  private readonly _searching = signal(false);
  private readonly _status = signal<LoadStatus>('idle');
  private readonly _loadError = signal('');
  private readonly _hasMore = signal(false);
  private readonly _loadingMore = signal(false);
  private readonly _moreError = signal('');
  private readonly _lastOpenedId = signal<number | null>(null);

  readonly quotes = this._quotes.asReadonly();
  readonly mine = this._mine.asReadonly();
  readonly query = this._query.asReadonly();
  readonly status = this._status.asReadonly();
  readonly loadError = this._loadError.asReadonly();
  readonly hasMore = this._hasMore.asReadonly();
  readonly loadingMore = this._loadingMore.asReadonly();
  readonly moreError = this._moreError.asReadonly();
  readonly lastOpenedId = this._lastOpenedId.asReadonly();

  /** The search term of the list on screen; `query` may still be ahead of it. */
  readonly term = this._term.asReadonly();
  readonly total = this._total.asReadonly();
  readonly searching = this._searching.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.searchTimer));
    // The next person on this browser must not see the last one's quotes.
    effect(() => {
      this.auth.userId();
      untracked(() => this.setMine(false));
    });
  }

  ensureLoaded(): void {
    if (this._status() === 'loading' || this._status() === 'success') {
      return;
    }
    this.load();
  }

  load(): void {
    this.cancelRequests();
    this._status.set('loading');
    this.fetchFirstPage();
  }

  setMine(mine: boolean): void {
    if (mine === this._mine()) {
      return;
    }
    this._mine.set(mine);
    this._quotes.set([]);
    this.scrollTop = 0;
    this.load();
  }

  loadMore(): void {
    if (
      this._status() !== 'success' ||
      this._searching() ||
      this._loadingMore() ||
      !this._hasMore()
    ) {
      return;
    }
    const nextPage = this.page + 1;
    this._loadingMore.set(true);
    this._moreError.set('');
    this.moreRequest = this.api.getPage(nextPage, PAGE_SIZE, this._term(), this._mine()).subscribe({
      next: ({ items: quotes, total }) => {
        this.page = nextPage;
        const known = new Set(this._quotes().map((q) => q.id));
        this._quotes.update((current) => [...current, ...quotes.filter((q) => !known.has(q.id))]);
        this._total.set(Math.max(total, this._quotes().length));
        this._hasMore.set(quotes.length === PAGE_SIZE && this._quotes().length < this._total());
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
    this.scrollTop = 0;
    this._status.set('idle');
  }

  setQuery(value: string): void {
    const changed = value.trim() !== this._query().trim();
    this._query.set(value);
    if (!changed) {
      return;
    }
    this.cancelRequests();
    if (this._status() === 'idle') {
      return;
    }
    this._searching.set(true);
    this.searchTimer = setTimeout(() => this.fetchFirstPage(), SEARCH_DELAY_MS);
  }

  clearQuery(): void {
    this.setQuery('');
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

  private fetchFirstPage(): void {
    const term = this._query().trim();
    this.request = this.api.getPage(1, PAGE_SIZE, term, this._mine()).subscribe({
      next: ({ items, total }) => {
        if (term !== this._term()) {
          this.scrollTop = 0;
        }
        this.page = 1;
        this._term.set(term);
        this._total.set(total);
        this._hasMore.set(items.length === PAGE_SIZE && items.length < total);
        this._quotes.set(items);
        this._searching.set(false);
        this._status.set('success');
      },
      error: (error: unknown) => {
        this._loadError.set(toAppError(error).message);
        this._searching.set(false);
        this._status.set('error');
      },
    });
  }

  private cancelRequests(): void {
    clearTimeout(this.searchTimer);
    this._searching.set(false);
    this.request?.unsubscribe();
    this.moreRequest?.unsubscribe();
    this._loadingMore.set(false);
    this._moreError.set('');
  }
}
