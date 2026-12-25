import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Auth } from '../../../core/auth/auth';
import { Quote } from '../data/quote.model';
import { QuotesStore } from '../data/quotes-store';
import { QuoteList } from './quote-list';

const quotes: Quote[] = [
  { id: 1, author: 'Ada Lovelace', text: 'The engine weaves patterns.', createdAtUtc: '2026-01-01T00:00:00Z' },
  { id: 2, author: 'Alan Turing', text: 'We can only see a short distance ahead.', createdAtUtc: '2026-01-02T00:00:00Z' },
  { id: 3, author: 'Grace Hopper', text: 'A ship in port is safe.', createdAtUtc: '2026-01-03T00:00:00Z' },
];

describe('QuoteList', () => {
  let fixture: ComponentFixture<QuoteList>;
  let http: HttpTestingController;
  let store: QuotesStore;

  function configure(): void {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(QuotesStore);
  }

  function create(): QuoteList {
    fixture = TestBed.createComponent(QuoteList);
    return fixture.componentInstance;
  }

  function setup(): QuoteList {
    configure();
    return create();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function flushQuotes(data: Quote[]): void {
    http.expectOne((r) => r.url === '/api/quotes').flush(data);
  }

  function links(): HTMLAnchorElement[] {
    return Array.from(el().querySelectorAll<HTMLAnchorElement>('a.quotes__item'));
  }

  function typeAndWait(change: () => void): void {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    change();
    vi.advanceTimersByTime(300);
    vi.useRealTimers();
  }

  async function search(term: string, result: Quote[]): Promise<void> {
    typeAndWait(() => store.setQuery(term));
    http.expectOne((r) => r.params.get('search') === term).flush(result);
    await fixture.whenStable();
  }

  function resultStatus(): string {
    return el().querySelector('.quotes__result-status')?.textContent?.trim() ?? '';
  }

  afterEach(() => http.verify());

  describe('states', () => {
    it('load_requestPending_showsLoadingStatus', async () => {
      setup();
      await fixture.whenStable();

      expect(store.status()).toBe('loading');
      const statuses = Array.from(el().querySelectorAll('[role="status"]')).map((s) => s.textContent);
      expect(statuses.some((t) => t?.includes('Loading quotes'))).toBe(true);
      http.expectOne((r) => r.url === '/api/quotes');
    });

    it('load_requestSucceeds_showsQuotesAndCount', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      expect(store.status()).toBe('success');
      expect(el().querySelectorAll('li')).toHaveLength(3);
      expect(el().textContent).toContain('Showing 3 of 3 quotes');
    });

    it('load_requestFails_showsFriendlyErrorAndRetryRecovers', async () => {
      setup();
      http
        .expectOne((r) => r.url === '/api/quotes')
        .flush('SQL exploded: secret internals', { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      const alert = el().querySelector('[role="alert"]');
      expect(store.status()).toBe('error');
      expect(alert?.textContent).toContain('Something went wrong on our side.');
      expect(el().textContent).not.toContain('SQL exploded');

      (alert?.querySelector('button') as HTMLButtonElement).click();
      await fixture.whenStable();
      expect(store.status()).toBe('loading');

      flushQuotes(quotes);
      await fixture.whenStable();
      expect(store.status()).toBe('success');
      expect(el().querySelector('[role="alert"]')).toBeNull();
    });

    it('load_apiReturnsEmptyArray_showsEmptyMessage', async () => {
      setup();
      flushQuotes([]);
      await fixture.whenStable();

      expect(el().textContent).toContain('There are no quotes yet.');
      expect(el().querySelector('li')).toBeNull();
    });

    it('search_noMatch_showsNoMatchMessageAndClearRestoresList', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      await search('zzz', []);
      expect(el().textContent).toContain('No quotes match "zzz".');
      expect(resultStatus()).toBe('0 quotes match "zzz"');

      const clear = Array.from(el().querySelectorAll('button')).find(
        (b) => b.textContent?.trim() === 'Clear search',
      );
      typeAndWait(() => clear?.click());
      flushQuotes(quotes);
      await fixture.whenStable();
      expect(store.query()).toBe('');
      expect(el().querySelectorAll('li')).toHaveLength(3);
    });

    it('search_typed_keepsTheInputAndAnnouncesSearching', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();
      const input = el().querySelector<HTMLInputElement>('#quote-search') as HTMLInputElement;

      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      input.value = 'turing';
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      const whileWaiting = resultStatus();
      vi.advanceTimersByTime(300);
      vi.useRealTimers();
      http.expectOne((r) => r.params.get('search') === 'turing').flush([quotes[1]]);
      await fixture.whenStable();

      expect(whileWaiting).toBe('Searching…');
      expect(el().querySelector('#quote-search')).toBe(input);
      expect(input.getAttribute('maxlength')).toBe('100');
      expect(resultStatus()).toBe('1 quote matches "turing"');
      expect(el().querySelectorAll('li')).toHaveLength(1);
    });

    it('search_requestFails_showsErrorAndKeepsTheTypedTerm', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      typeAndWait(() => store.setQuery('ada'));
      http
        .expectOne((r) => r.params.get('search') === 'ada')
        .flush('x', { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      expect(el().querySelector('[role="alert"]')).not.toBeNull();
      expect(el().querySelector<HTMLInputElement>('#quote-search')?.value).toBe('ada');
    });
  });

  describe('links to the detail', () => {
    it('render_quotesLoaded_eachQuoteLinksToItsDetailPage', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      expect(links()).toHaveLength(3);
      expect(links().map((a) => a.getAttribute('href'))).toEqual([
        '/quotes/1',
        '/quotes/2',
        '/quotes/3',
      ]);
      expect(links()[0].textContent).toContain(quotes[0].text);
      expect(links()[0].textContent).toContain(quotes[0].author);
      expect(el().querySelector('app-quote-detail')).toBeNull();
    });

    it('render_nothingOpenedYet_noItemHasATransitionName', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      expect(links().some((a) => a.style.getPropertyValue('view-transition-name') !== '')).toBe(
        false,
      );
    });

    it('open_linkClicked_namesOnlyThatItemAndRemembersIt', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();
      vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

      links()[1].click();

      // Already set on click, before any render, so the browser's old snapshot has it.
      expect(links()[1].style.getPropertyValue('view-transition-name')).toBe('quote-2');
      await fixture.whenStable();
      expect(store.lastOpenedId()).toBe(2);
      expect(links().map((a) => a.style.getPropertyValue('view-transition-name'))).toEqual([
        '',
        'quote-2',
        '',
      ]);
    });

    it('render_returningToList_keepsQuotesPagesAndSearchWithoutARequest', async () => {
      setup();
      http.expectOne((r) => r.url === '/api/quotes').flush(
        Array.from({ length: 20 }, (_, i) => ({ ...quotes[0], id: i + 1, text: `Text ${i + 1}` })),
      );
      await fixture.whenStable();
      store.loadMore();
      http
        .expectOne((r) => r.url === '/api/quotes' && r.params.get('page') === '2')
        .flush([{ ...quotes[1], id: 21, text: 'Text 21' }]);
      await search('Text 2', [{ ...quotes[1], id: 21, text: 'Text 21' }]);
      store.markOpened(21);
      fixture.destroy();

      create();
      await fixture.whenStable();

      http.expectNone((r) => r.url === '/api/quotes');
      expect(el().querySelector<HTMLInputElement>('#quote-search')?.value).toBe('Text 2');
      expect(resultStatus()).toBe('1 quote matches "Text 2"');
      const named = links().filter((a) => a.style.getPropertyValue('view-transition-name') !== '');
      expect(named.map((a) => a.getAttribute('href'))).toEqual(['/quotes/21']);
    });

    it('render_returningToList_restoresTheScrollPosition', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();
      // jsdom does no layout, so the window position has to be faked.
      vi.spyOn(window, 'scrollY', 'get').mockReturnValue(300);
      window.dispatchEvent(new Event('scroll'));
      fixture.destroy();

      const setScrollTop = vi.spyOn(Element.prototype, 'scrollTop', 'set');
      create();
      await fixture.whenStable();

      expect(setScrollTop).toHaveBeenCalledWith(300);
      expect(store.takeScroll()).toBe(0);
      setScrollTop.mockRestore();
    });
  });

  describe('paging', () => {
    function makeQuotes(from: number, count: number): Quote[] {
      return Array.from({ length: count }, (_, i) => ({
        id: from + i,
        author: `Author ${from + i}`,
        text: `Text ${from + i}`,
        createdAtUtc: '2026-01-01T00:00:00',
      }));
    }

    function pageRequest(page: number) {
      return http.expectOne(
        (r) =>
          r.url === '/api/quotes' &&
          r.params.get('page') === String(page) &&
          r.params.get('size') === '20',
      );
    }

    function moreButton(): HTMLButtonElement | null {
      return el().querySelector<HTMLButtonElement>('button.quotes__more');
    }

    function cardTexts(): string[] {
      return Array.from(el().querySelectorAll('a.quotes__item .quotes__text')).map(
        (s) => s.textContent?.trim() ?? '',
      );
    }

    it('render_fullFirstPage_showsLoadMoreAndLoadedCount', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      expect(moreButton()?.textContent).toContain('Load more');
      expect(el().textContent).toContain('Showing 20 of 20 quotes');
    });

    it('render_shortFirstPage_hidesLoadMore', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 5));
      await fixture.whenStable();

      expect(moreButton()).toBeNull();
      expect(el().textContent).toContain('Showing 5 of 5 quotes');
    });

    it('loadMore_clicked_requestsNextPageAndAppends', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      moreButton()?.click();
      await fixture.whenStable();
      expect(store.loadingMore()).toBe(true);
      expect(moreButton()?.getAttribute('aria-disabled')).toBe('true');
      expect(el().textContent).toContain('Loading more quotes');

      pageRequest(2).flush(makeQuotes(21, 6));
      await fixture.whenStable();

      expect(store.quotes()).toHaveLength(26);
      expect(cardTexts()[0]).toBe('Text 1');
      expect(cardTexts()[25]).toBe('Text 26');
      expect(store.loadingMore()).toBe(false);
      expect(moreButton()).toBeNull();
      expect(el().textContent).toContain('Showing 26 of 26 quotes');
    });

    it('loadMore_clickedWhileLoading_makesOnlyOneRequest', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      moreButton()?.click();
      moreButton()?.click();
      await fixture.whenStable();
      moreButton()?.click();

      pageRequest(2);
    });

    it('loadMore_requestFails_showsFriendlyErrorAndRetryRequestsSamePage', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      moreButton()?.click();
      pageRequest(2).flush('SQL exploded', { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      expect(el().querySelectorAll('li')).toHaveLength(20);
      const alert = el().querySelector('[role="alert"]');
      expect(alert?.textContent).toContain('Something went wrong on our side.');
      expect(el().textContent).not.toContain('SQL exploded');

      (alert?.querySelector('button') as HTMLButtonElement).click();
      await fixture.whenStable();
      pageRequest(2).flush(makeQuotes(21, 3));
      await fixture.whenStable();

      expect(el().querySelectorAll('li')).toHaveLength(23);
      expect(el().querySelector('[role="alert"]')).toBeNull();
    });
  });

  describe('notice', () => {
    const added = 'Quote 12 added successfully';

    function noticeStatus(): HTMLElement | null {
      return el().querySelector<HTMLElement>('app-toast [role="status"]');
    }

    function dismissButton(): HTMLButtonElement | null {
      return el().querySelector<HTMLButtonElement>('app-toast button');
    }

    it('render_noticeInStore_showsItInTheStatusLineAndFocusesTheHeading', async () => {
      configure();
      store.showNotice(added);
      create();
      document.body.appendChild(el());
      await fixture.whenStable();

      const focused = document.activeElement;
      flushQuotes(quotes);
      el().remove();

      expect(noticeStatus()?.textContent?.trim()).toBe(added);
      expect(dismissButton()?.getAttribute('aria-label')).toBe('Dismiss notification');
      const heading = el().querySelector('#quotes-heading');
      expect(heading?.getAttribute('tabindex')).toBe('-1');
      expect(focused).toBe(heading);
    });

    it('render_noNotice_keepsAnEmptyStatusLineAndDoesNotMoveFocus', async () => {
      setup();
      document.body.appendChild(el());
      await fixture.whenStable();

      const focused = document.activeElement;
      flushQuotes(quotes);
      el().remove();

      expect(noticeStatus()).not.toBeNull();
      expect(noticeStatus()?.textContent?.trim()).toBe('');
      expect(dismissButton()).toBeNull();
      expect(focused).not.toBe(el().querySelector('#quotes-heading'));
    });

    it('dismiss_clicked_removesTheNotice', async () => {
      configure();
      store.showNotice(added);
      create();
      await fixture.whenStable();
      flushQuotes(quotes);

      dismissButton()?.click();
      await fixture.whenStable();

      expect(noticeStatus()?.textContent?.trim()).toBe('');
      expect(dismissButton()).toBeNull();
    });

    it('render_returningToList_doesNotShowTheNoticeAgain', async () => {
      configure();
      store.showNotice(added);
      create();
      await fixture.whenStable();
      flushQuotes(quotes);
      expect(noticeStatus()?.textContent?.trim()).toBe(added);
      fixture.destroy();

      create();
      await fixture.whenStable();

      expect(noticeStatus()?.textContent?.trim()).toBe('');
      expect(dismissButton()).toBeNull();
    });
  });

  describe('header', () => {
    async function signIn(): Promise<void> {
      TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
      http
        .expectOne('/api/auth/login')
        .flush({ access_token: 'a', refresh_token: 'r', expires_in: 900 });
    }

    async function signedIn(): Promise<QuoteList> {
      const cmp = setup();
      flushQuotes(quotes);
      await signIn();
      await fixture.whenStable();
      return cmp;
    }

    it('addQuote_rendered_isALinkToTheNewQuotePageWithNoInlineForm', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      const add = el().querySelector('.hero__add');
      expect(add?.tagName).toBe('A');
      expect(add?.getAttribute('href')).toBe('/quotes/new');
      expect(add?.textContent).toContain('Add Your Quote');
      expect(el().querySelectorAll('a[href="/quotes/new"]')).toHaveLength(1);
      expect(el().querySelector('app-quote-form')).toBeNull();
    });

    it('header_signedOut_linksToLoginAndShowsNoLogOut', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      const link = el().querySelector('a.app-header__login');
      expect(link?.getAttribute('href')).toBe('/login?returnUrl=%2Fquotes');
      expect(el().querySelector('.app-header__logout')).toBeNull();
    });

    it('header_signedIn_showsEmailAndLogOutBringsBackLogIn', async () => {
      await signedIn();
      expect(el().querySelector('.app-header__login')).toBeNull();

      (el().querySelector('.app-header__avatar') as HTMLButtonElement).click();
      await fixture.whenStable();
      expect(el().querySelector('.app-header__email')?.textContent?.trim()).toBe('ada@quotes.local');
      (el().querySelector('.app-header__logout') as HTMLButtonElement).click();
      http.expectOne('/api/auth/logout').flush(null);
      await fixture.whenStable();

      expect(el().querySelector('.app-header__login')).not.toBeNull();
      expect(el().textContent).toContain('You are logged out.');
    });
  });

  describe('count badge', () => {
    function badge(): string | undefined {
      return el().querySelector('.quotes__count')?.textContent?.trim();
    }

    it('render_quotesLoaded_showsTheTotalFromTheServer', async () => {
      setup();
      await fixture.whenStable();
      const whileLoading = badge();
      http.expectOne((r) => r.url === '/api/quotes').flush(quotes, {
        headers: { 'X-Total-Count': '124' },
      });
      await fixture.whenStable();

      expect(whileLoading).toBeUndefined();
      expect(badge()).toBe('124 available');
    });
  });

  describe('document title', () => {
    it('effect_visibleCountChanges_updatesDocumentTitle', async () => {
      setup();
      const title = TestBed.inject(Title);
      flushQuotes(quotes);
      await fixture.whenStable();
      expect(title.getTitle()).toBe('Quotes (3)');

      await search('ada', [quotes[0]]);
      expect(title.getTitle()).toBe('Quotes (1)');
    });
  });
});
