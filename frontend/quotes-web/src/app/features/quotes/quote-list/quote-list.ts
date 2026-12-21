import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Subscription } from 'rxjs';

import { Quote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';
import { QuoteDetail } from '../quote-detail/quote-detail';

export type LoadStatus = 'loading' | 'error' | 'success';

/** The API has no total count: a page shorter than this is the last one. */
const PAGE_SIZE = 20;

@Component({
  selector: 'app-quote-list',
  imports: [QuoteDetail],
  templateUrl: './quote-list.html',
  styleUrl: './quote-list.css',
})
export class QuoteList {
  private readonly api = inject(QuotesApi);
  private readonly titleService = inject(Title);

  /** The in-flight request, so a new load() can cancel it. */
  private request?: Subscription;

  /** The in-flight "load more" request. Separate, so Refresh can cancel it. */
  private moreRequest?: Subscription;

  /** The last page that was loaded. */
  private page = 1;

  readonly quotes = signal<Quote[]>([]);
  readonly query = signal('');
  readonly status = signal<LoadStatus>('loading');

  /** The id of the selected quote, or null before any selection. */
  readonly selectedId = signal<number | null>(null);

  /** True while the last loaded page was full, so another page may exist. */
  readonly hasMore = signal(false);
  readonly loadingMore = signal(false);
  readonly moreError = signal(false);

  readonly visibleQuotes = computed(() => {
    const term = this.query().trim().toLowerCase();
    if (term === '') {
      return this.quotes();
    }
    return this.quotes().filter(
      (q) => q.author.toLowerCase().includes(term) || q.text.toLowerCase().includes(term),
    );
  });

  constructor() {
    // Side effect outside Angular: the browser tab title shows the visible count.
    effect(() => {
      const count = this.visibleQuotes().length;
      this.titleService.setTitle(
        this.status() === 'success' ? `Quotes (${count})` : 'Quotes',
      );
    });

    inject(DestroyRef).onDestroy(() => {
      this.request?.unsubscribe();
      this.moreRequest?.unsubscribe();
    });

    this.load();
  }

  /**
   * Loads page 1. Cancels any request still running (including a "load more"), so an older
   * response can never overwrite a newer one.
   */
  load(): void {
    this.request?.unsubscribe();
    this.moreRequest?.unsubscribe();
    this.loadingMore.set(false);
    this.moreError.set(false);
    this.status.set('loading');
    this.request = this.api.getPage(1, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = 1;
        this.hasMore.set(quotes.length === PAGE_SIZE);
        this.quotes.set(quotes);
        // A refreshed list may no longer contain the selected quote: don't keep a dangling selection.
        const selected = this.selectedId();
        if (selected !== null && !quotes.some((q) => q.id === selected)) {
          this.selectedId.set(null);
        }
        this.status.set('success');
      },
      error: () => this.status.set('error'),
    });
  }

  /** Appends the next page. Ignored while one is already loading or when there is no more. */
  loadMore(): void {
    if (this.loadingMore() || !this.hasMore()) {
      return;
    }
    const nextPage = this.page + 1;
    this.loadingMore.set(true);
    this.moreError.set(false);
    this.moreRequest = this.api.getPage(nextPage, PAGE_SIZE).subscribe({
      next: (quotes) => {
        this.page = nextPage;
        this.hasMore.set(quotes.length === PAGE_SIZE);
        // Offset paging can repeat an item if the data changed between requests: skip known ids.
        const known = new Set(this.quotes().map((q) => q.id));
        this.quotes.update((current) => [...current, ...quotes.filter((q) => !known.has(q.id))]);
        this.loadingMore.set(false);
      },
      error: () => {
        this.loadingMore.set(false);
        this.moreError.set(true);
      },
    });
  }

  select(id: number): void {
    this.selectedId.set(id);
  }

  onSearch(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  clearSearch(): void {
    this.query.set('');
  }
}
