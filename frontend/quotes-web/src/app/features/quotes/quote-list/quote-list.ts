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

  readonly userName = computed(() => this.auth.email().split('@')[0]);
  readonly loggedOut = signal(false);

  constructor() {
    effect(() => {
      const count = this.store.visibleQuotes().length;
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
    this.store.query.set((event.target as HTMLInputElement).value);
  }

  clearSearch(): void {
    this.store.query.set('');
  }
}
