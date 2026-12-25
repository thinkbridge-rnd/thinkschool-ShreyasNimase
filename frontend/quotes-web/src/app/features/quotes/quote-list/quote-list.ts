import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';

import { AppHeader } from '../../../shared/ui/app-header/app-header';
import { Toast } from '../../../shared/ui/toast/toast';
import { addedAgo } from '../data/added-ago';
import { QuotesStore } from '../data/quotes-store';
import { QuoteHero } from '../quote-hero/quote-hero';

@Component({
  selector: 'app-quote-list',
  imports: [AppHeader, QuoteHero, RouterLink, Toast],
  templateUrl: './quote-list.html',
  styleUrls: ['./quote-list.css', './quote-card.css'],
  host: { '(window:scroll)': 'onScroll()' },
})
export class QuoteList {
  private readonly titleService = inject(Title);
  private readonly injector = inject(Injector);
  protected readonly store = inject(QuotesStore);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly notice = signal('');
  readonly resultText = computed(() => {
    if (this.store.searching()) {
      return 'Searching…';
    }
    if (this.store.status() !== 'success') {
      return '';
    }
    const term = this.store.term();
    const total = this.store.total();
    if (term === '') {
      return `Showing ${this.store.quotes().length} of ${total} quotes`;
    }
    return `${total} ${total === 1 ? 'quote matches' : 'quotes match'} "${term}"`;
  });

  constructor() {
    const notice = this.store.takeNotice();
    if (notice !== '') {
      // Filled after the first render so screen readers announce the status change.
      afterNextRender(() => {
        this.notice.set(notice);
        this.heading().nativeElement.focus();
      });
    }

    effect(() => {
      const count = this.store.total();
      this.titleService.setTitle(
        this.store.status() === 'success' ? `Quotes (${count})` : 'Quotes',
      );
    });

    effect(() => {
      if (this.store.status() !== 'success') {
        return;
      }
      const top = this.store.takeScroll();
      if (top > 0) {
        afterNextRender(() => (document.documentElement.scrollTop = top), {
          injector: this.injector,
        });
      }
    });

    this.store.ensureLoaded();
  }

  open(event: Event, id: number): void {
    this.store.markOpened(id);
    // Set now, not at the next render: the browser snapshots the old page as navigation starts.
    (event.currentTarget as HTMLElement).style.setProperty('view-transition-name', `quote-${id}`);
  }

  transitionName(id: number): string | null {
    return this.store.lastOpenedId() === id ? `quote-${id}` : null;
  }

  onScroll(): void {
    this.store.saveScroll(window.scrollY);
  }

  addedAgo(createdAtUtc: string): string {
    return addedAgo(createdAtUtc, new Date());
  }

  onSearch(event: Event): void {
    this.store.setQuery((event.target as HTMLInputElement).value);
  }

  dismissNotice(): void {
    this.notice.set('');
  }

  clearSearch(): void {
    this.store.clearQuery();
  }
}
