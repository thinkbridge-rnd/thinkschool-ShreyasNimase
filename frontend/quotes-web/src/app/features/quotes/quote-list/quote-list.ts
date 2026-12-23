import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { Location } from '@angular/common';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { Auth } from '../../../core/auth/auth';
import { Quote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';
import { QuoteDetail } from '../quote-detail/quote-detail';
import { QuoteForm } from '../quote-form/quote-form';
import { QuoteFormSignal } from '../quote-form-signal/quote-form-signal';

export type LoadStatus = 'loading' | 'error' | 'success';

export type FormVariant = 'reactive' | 'signal';

const PAGE_SIZE = 20;

@Component({
  selector: 'app-quote-list',
  imports: [QuoteDetail, QuoteForm, QuoteFormSignal, RouterLink],
  templateUrl: './quote-list.html',
  styleUrls: ['./quote-list.css', './quote-list-header.css'],
})
export class QuoteList {
  private readonly api = inject(QuotesApi);
  private readonly titleService = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  protected readonly auth = inject(Auth);
  private readonly router = inject(Router);
  private readonly location = inject(Location);

  private request?: Subscription;

  private moreRequest?: Subscription;

  private page = 1;

  readonly formOpen = signal(false);
  readonly formVariant = signal<FormVariant>('reactive');

  readonly userName = computed(() => this.auth.email().split('@')[0]);
  readonly loggedOut = signal(false);

  readonly quotes = signal<Quote[]>([]);
  readonly query = signal('');
  readonly status = signal<LoadStatus>('loading');

  readonly selectedId = signal<number | null>(null);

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

    const state = this.location.getState() as { openAddForm?: boolean } | null;
    if (state?.openAddForm && this.auth.isSignedIn()) {
      this.openForm();
    }
  }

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
        const selected = this.selectedId();
        if (selected !== null && !quotes.some((q) => q.id === selected)) {
          this.selectedId.set(null);
        }
        this.status.set('success');
      },
      error: () => this.status.set('error'),
    });
  }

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

  toggleForm(): void {
    if (this.formOpen()) {
      this.formOpen.set(false);
    } else if (this.auth.isSignedIn()) {
      this.openForm();
    } else {
      void this.router.navigate(['/login'], {
        queryParams: { returnUrl: '/quotes', reason: 'add-quote' },
      });
    }
  }

  closeForm(): void {
    this.formOpen.set(false);
    this.focus('.quotes__add-button');
  }

  logOut(): void {
    this.formOpen.set(false);
    this.auth.signOut();
    this.loggedOut.set(true);
    this.focus('.quotes__login');
  }

  private openForm(): void {
    this.loggedOut.set(false);
    this.formOpen.set(true);
    this.focus(this.formVariant() === 'signal' ? '#sf-quote-author' : '#quote-author');
  }

  private focus(selector: string): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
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
