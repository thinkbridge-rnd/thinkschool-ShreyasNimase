import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { QuotesStore } from '../data/quotes-store';

@Component({
  selector: 'app-quote-list',
  imports: [RouterLink],
  templateUrl: './quote-list.html',
  styleUrls: ['./quote-list.css', './quote-list-header.css'],
})
export class QuoteList {
  private readonly titleService = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  protected readonly auth = inject(Auth);
  protected readonly store = inject(QuotesStore);

  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly userName = computed(() => this.auth.email().split('@')[0]);
  readonly loggedOut = signal(false);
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
      const element = this.scroller()?.nativeElement;
      if (!element) {
        return;
      }
      const top = this.store.takeScroll();
      if (top > 0) {
        afterNextRender(() => (element.scrollTop = top), { injector: this.injector });
      }
    });

    effect(() => {
      this.store.term();
      const element = untracked(this.scroller)?.nativeElement;
      if (element) {
        element.scrollTop = 0;
      }
    });

    this.store.ensureLoaded();
  }

  logOut(): void {
    this.auth.signOut();
    this.loggedOut.set(true);
    this.focus('.quotes__login');
  }

  open(event: Event, id: number): void {
    this.store.markOpened(id);
    // Set now, not at the next render: the browser snapshots the old page as navigation starts.
    (event.currentTarget as HTMLElement).style.setProperty('view-transition-name', `quote-${id}`);
  }

  transitionName(id: number): string | null {
    return this.store.lastOpenedId() === id ? `quote-${id}` : null;
  }

  onScroll(event: Event): void {
    this.store.saveScroll((event.target as HTMLElement).scrollTop);
  }

  private focus(selector: string): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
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
