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

  readonly quotes = signal<Quote[]>([]);
  readonly query = signal('');
  readonly status = signal<LoadStatus>('idle');
  readonly loadError = signal('');

  readonly hasMore = signal(false);
  readonly loadingMore = signal(false);
  readonly moreError = signal('');

  readonly lastOpenedId = signal<number | null>(null);

  readonly visibleQuotes = computed(() => {
    const term = this.query().trim().toLowerCase();
    if (term === '') {
      return this.quotes();
    }
    return this.quotes().filter(
      (q) => q.author.toLowerCase().includes(term) || q.text.toLowerCase().includes(term),
    );
  });

  ensureLoaded(): void {
    if (this.status() === 'loading' || this.status() === 'success') {
      return;
    }
    this.load();
  }

  load(): void {
    this.request?.unsubscribe();
    this.moreRequest?.unsubscribe();
    this.loadingMore.set(false);
    this.moreError.set('');
    this.status.set('loading');
    this.request = this.api.getPage(1, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = 1;
        this.hasMore.set(quotes.length === PAGE_SIZE);
        this.quotes.set(quotes);
        this.status.set('success');
      },
      error: (error: unknown) => {
        this.loadError.set(toAppError(error).message);
        this.status.set('error');
      },
    });
  }

  loadMore(): void {
    if (this.loadingMore() || !this.hasMore()) {
      return;
    }
    const nextPage = this.page + 1;
    this.loadingMore.set(true);
    this.moreError.set('');
    this.moreRequest = this.api.getPage(nextPage, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = nextPage;
        this.hasMore.set(quotes.length === PAGE_SIZE);
        const known = new Set(this.quotes().map((q) => q.id));
        this.quotes.update((current) => [...current, ...quotes.filter((q) => !known.has(q.id))]);
        this.loadingMore.set(false);
      },
      error: (error: unknown) => {
        this.loadingMore.set(false);
        this.moreError.set(toAppError(error).message);
      },
    });
  }

  markOpened(id: number): void {
    this.lastOpenedId.set(id);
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
}
