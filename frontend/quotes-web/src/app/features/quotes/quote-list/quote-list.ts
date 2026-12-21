import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Subscription } from 'rxjs';

import { Quote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';

export type LoadStatus = 'loading' | 'error' | 'success';

@Component({
  selector: 'app-quote-list',
  templateUrl: './quote-list.html',
  styleUrl: './quote-list.css',
})
export class QuoteList {
  private readonly api = inject(QuotesApi);
  private readonly titleService = inject(Title);

  /** The in-flight request, so a new load() can cancel it. */
  private request?: Subscription;

  readonly quotes = signal<Quote[]>([]);
  readonly query = signal('');
  readonly status = signal<LoadStatus>('loading');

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

    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());

    this.load();
  }

  /** Cancels any request still running, so an older response can never overwrite a newer one. */
  load(): void {
    this.request?.unsubscribe();
    this.status.set('loading');
    this.request = this.api.getPage(1, 20).subscribe({
      next: (quotes) => {
        this.quotes.set(quotes);
        this.status.set('success');
      },
      error: () => this.status.set('error'),
    });
  }

  onSearch(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  clearSearch(): void {
    this.query.set('');
  }
}
