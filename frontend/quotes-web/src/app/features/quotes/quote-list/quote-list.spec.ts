import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';

import { Quote } from '../data/quote.model';
import { QuoteList } from './quote-list';

const quotes: Quote[] = [
  { id: 1, author: 'Ada Lovelace', text: 'The engine weaves patterns.', createdAtUtc: '2026-01-01T00:00:00Z' },
  { id: 2, author: 'Alan Turing', text: 'We can only see a short distance ahead.', createdAtUtc: '2026-01-02T00:00:00Z' },
  { id: 3, author: 'Grace Hopper', text: 'A ship in port is safe.', createdAtUtc: '2026-01-03T00:00:00Z' },
];

describe('QuoteList', () => {
  let fixture: ComponentFixture<QuoteList>;
  let http: HttpTestingController;

  function setup(): QuoteList {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteList);
    return fixture.componentInstance;
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function flushQuotes(data: Quote[]): void {
    http.expectOne((r) => r.url === '/api/quotes').flush(data);
  }

  afterEach(() => http.verify());

  describe('visibleQuotes', () => {
    it('visibleQuotes_queryEmpty_returnsAllQuotes', () => {
      const cmp = setup();
      cmp.quotes.set(quotes);
      expect(cmp.visibleQuotes()).toHaveLength(3);
      http.expectOne((r) => r.url === '/api/quotes');
    });

    it('visibleQuotes_queryChanges_filtersByAuthorOrTextIgnoringCase', () => {
      const cmp = setup();
      cmp.quotes.set(quotes);

      cmp.query.set('TURING');
      expect(cmp.visibleQuotes().map((q) => q.id)).toEqual([2]);

      cmp.query.set('a ship');
      expect(cmp.visibleQuotes().map((q) => q.id)).toEqual([3]);

      cmp.query.set('nothing matches this');
      expect(cmp.visibleQuotes()).toEqual([]);

      cmp.query.set('  ');
      expect(cmp.visibleQuotes()).toHaveLength(3);
      http.expectOne((r) => r.url === '/api/quotes');
    });

    it('visibleQuotes_quotesChange_recomputes', () => {
      const cmp = setup();
      cmp.query.set('grace');
      expect(cmp.visibleQuotes()).toEqual([]);

      cmp.quotes.set(quotes);
      expect(cmp.visibleQuotes().map((q) => q.id)).toEqual([3]);
      http.expectOne((r) => r.url === '/api/quotes');
    });
  });

  describe('states', () => {
    it('load_requestPending_showsLoadingStatus', async () => {
      const cmp = setup();
      await fixture.whenStable();

      expect(cmp.status()).toBe('loading');
      // The detail pane also has a status element, so look at all of them.
      const statuses = Array.from(el().querySelectorAll('[role="status"]')).map((s) => s.textContent);
      expect(statuses.some((t) => t?.includes('Loading quotes'))).toBe(true);
      http.expectOne((r) => r.url === '/api/quotes');
    });

    it('load_requestSucceeds_showsQuotesAndCount', async () => {
      const cmp = setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      expect(cmp.status()).toBe('success');
      expect(el().querySelectorAll('li')).toHaveLength(3);
      expect(el().textContent).toContain('Showing 3 of 3 quotes');
    });

    it('load_requestFails_showsFriendlyErrorAndRetryRecovers', async () => {
      const cmp = setup();
      http
        .expectOne((r) => r.url === '/api/quotes')
        .flush('SQL exploded: secret internals', { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      const alert = el().querySelector('[role="alert"]');
      expect(cmp.status()).toBe('error');
      expect(alert?.textContent).toContain("couldn't load");
      expect(el().textContent).not.toContain('SQL exploded');

      (alert?.querySelector('button') as HTMLButtonElement).click();
      await fixture.whenStable();
      expect(cmp.status()).toBe('loading');

      flushQuotes(quotes);
      await fixture.whenStable();
      expect(cmp.status()).toBe('success');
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
      const cmp = setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      cmp.query.set('zzz');
      await fixture.whenStable();
      expect(el().textContent).toContain('No quotes match "zzz".');

      const clear = Array.from(el().querySelectorAll('button')).find(
        (b) => b.textContent?.trim() === 'Clear search',
      );
      clear?.click();
      await fixture.whenStable();
      expect(cmp.query()).toBe('');
      expect(el().querySelectorAll('li')).toHaveLength(3);
    });
  });

  describe('selection', () => {
    function cardButtons(): HTMLButtonElement[] {
      return Array.from(el().querySelectorAll<HTMLButtonElement>('button.quotes__item'));
    }

    it('render_quotesLoaded_eachQuoteIsARealButtonAndNothingIsSelected', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      const buttons = cardButtons();
      expect(buttons).toHaveLength(3);
      expect(buttons[0].type).toBe('button');
      expect(buttons[0].textContent).toContain(quotes[0].text);
      expect(buttons[0].textContent).toContain(quotes[0].author);
      expect(buttons.every((b) => b.getAttribute('aria-pressed') === 'false')).toBe(true);
      expect(el().textContent).toContain('Select a quote');
    });

    it('select_cardClicked_marksItSelectedAndLoadsItsDetail', async () => {
      const cmp = setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      cardButtons()[1].click();
      await fixture.whenStable();

      expect(cmp.selectedId()).toBe(2);
      expect(cardButtons().map((b) => b.getAttribute('aria-pressed'))).toEqual([
        'false',
        'true',
        'false',
      ]);
      http.expectOne('/api/quotes/2').flush(quotes[1]);
      await fixture.whenStable();
      expect(el().querySelector('app-quote-detail')?.textContent).toContain(quotes[1].text);
    });

    it('render_detailAndList_detailComesFirstInDomOrder', async () => {
      setup();
      flushQuotes(quotes);
      await fixture.whenStable();

      const detail = el().querySelector('app-quote-detail') as Node;
      const list = el().querySelector('.quotes__list') as Node;
      expect(detail.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });

    it('load_refreshWithoutSelectedQuote_clearsSelection', async () => {
      const cmp = setup();
      flushQuotes(quotes);
      await fixture.whenStable();
      cmp.select(2);
      await fixture.whenStable();
      http.expectOne('/api/quotes/2').flush(quotes[1]);

      cmp.load();
      flushQuotes([quotes[0], quotes[2]]);
      await fixture.whenStable();

      expect(cmp.selectedId()).toBeNull();
      expect(el().textContent).toContain('Select a quote');
    });

    it('load_refreshStillContainsSelectedQuote_keepsSelection', async () => {
      const cmp = setup();
      flushQuotes(quotes);
      await fixture.whenStable();
      cmp.select(2);
      await fixture.whenStable();
      http.expectOne('/api/quotes/2').flush(quotes[1]);

      cmp.load();
      flushQuotes(quotes);
      await fixture.whenStable();

      expect(cmp.selectedId()).toBe(2);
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

    function cardIds(): string[] {
      return Array.from(el().querySelectorAll('button.quotes__item .quotes__text')).map(
        (s) => s.textContent?.trim() ?? '',
      );
    }

    it('render_fullFirstPage_showsLoadMoreAndLoadedCount', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      expect(moreButton()?.textContent).toContain('Load more');
      expect(el().textContent).toContain('Showing 20 of 20 loaded quotes');
    });

    it('render_shortFirstPage_hidesLoadMore', async () => {
      setup();
      pageRequest(1).flush(makeQuotes(1, 5));
      await fixture.whenStable();

      expect(moreButton()).toBeNull();
      expect(el().textContent).toContain('Showing 5 of 5 quotes');
    });

    it('loadMore_clicked_requestsNextPageAndAppends', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      moreButton()?.click();
      await fixture.whenStable();
      expect(cmp.loadingMore()).toBe(true);
      expect(moreButton()?.getAttribute('aria-disabled')).toBe('true');
      expect(el().textContent).toContain('Loading more quotes');

      pageRequest(2).flush(makeQuotes(21, 6));
      await fixture.whenStable();

      expect(cmp.quotes()).toHaveLength(26);
      expect(cardIds()[0]).toBe('Text 1');
      expect(cardIds()[25]).toBe('Text 26');
      expect(cmp.loadingMore()).toBe(false);
      expect(moreButton()).toBeNull();
      expect(el().textContent).toContain('Showing 26 of 26 quotes');
    });

    it('loadMore_emptyPageAfterFullPage_hidesLoadMore', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      cmp.loadMore();
      pageRequest(2).flush([]);
      await fixture.whenStable();

      expect(cmp.hasMore()).toBe(false);
      expect(moreButton()).toBeNull();
      expect(cmp.quotes()).toHaveLength(20);
    });

    it('loadMore_clickedWhileLoading_makesOnlyOneRequest', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      cmp.loadMore();
      cmp.loadMore();
      moreButton()?.click();

      pageRequest(2); // expectOne fails if there is more than one
    });

    it('loadMore_requestFails_keepsQuotesAndRetryRequestsSamePage', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      cmp.loadMore();
      pageRequest(2).flush('SQL exploded', { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      expect(cmp.quotes()).toHaveLength(20);
      expect(cmp.status()).toBe('success');
      const alert = el().querySelector('[role="alert"]');
      expect(alert?.textContent).toContain("couldn't load more");
      expect(el().textContent).not.toContain('SQL exploded');

      (alert?.querySelector('button') as HTMLButtonElement).click();
      await fixture.whenStable();
      pageRequest(2).flush(makeQuotes(21, 3));
      await fixture.whenStable();

      expect(cmp.quotes()).toHaveLength(23);
      expect(el().querySelector('[role="alert"]')).toBeNull();
    });

    it('load_refreshWhileLoadingMore_cancelsItAndResetsToPageOne', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      cmp.loadMore();
      const more = pageRequest(2);

      cmp.load();
      expect(more.cancelled).toBe(true);
      pageRequest(1).flush(makeQuotes(100, 3));
      await fixture.whenStable();

      expect(cmp.quotes().map((q) => q.id)).toEqual([100, 101, 102]);
      expect(cmp.loadingMore()).toBe(false);
      expect(cmp.hasMore()).toBe(false);
    });

    it('loadMore_pageRepeatsKnownId_doesNotShowItTwice', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();

      cmp.loadMore();
      pageRequest(2).flush(makeQuotes(20, 3)); // id 20 is already loaded
      await fixture.whenStable();

      expect(cmp.quotes().map((q) => q.id)).toEqual([...Array.from({ length: 22 }, (_, i) => i + 1)]);
    });

    it('loadMore_quoteSelected_keepsSelection', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();
      cmp.select(5);
      await fixture.whenStable();
      http.expectOne('/api/quotes/5');

      cmp.loadMore();
      pageRequest(2).flush(makeQuotes(21, 2));
      await fixture.whenStable();

      expect(cmp.selectedId()).toBe(5);
    });

    it('render_searchWhileMorePagesExist_showsLoadedOnlyHint', async () => {
      const cmp = setup();
      pageRequest(1).flush(makeQuotes(1, 20));
      await fixture.whenStable();
      expect(el().textContent).not.toContain('Searching loaded quotes only');

      cmp.query.set('Text 3');
      await fixture.whenStable();
      expect(el().textContent).toContain('Searching loaded quotes only');

      cmp.loadMore();
      pageRequest(2).flush(makeQuotes(21, 2));
      await fixture.whenStable();
      expect(el().textContent).not.toContain('Searching loaded quotes only');
    });
  });

  describe('stale responses', () => {
    it('load_calledTwice_cancelsOlderRequestAndKeepsNewerResult', async () => {
      const cmp = setup();
      const first = http.expectOne((r) => r.url === '/api/quotes');

      cmp.load();
      const second = http.expectOne((r) => r.url === '/api/quotes');

      expect(first.cancelled).toBe(true);
      second.flush([quotes[0]]);
      await fixture.whenStable();

      expect(cmp.quotes()).toEqual([quotes[0]]);
      expect(cmp.status()).toBe('success');
    });
  });

  describe('document title', () => {
    it('effect_visibleCountChanges_updatesDocumentTitle', async () => {
      const cmp = setup();
      const title = TestBed.inject(Title);
      flushQuotes(quotes);
      await fixture.whenStable();
      expect(title.getTitle()).toBe('Quotes (3)');

      cmp.query.set('ada');
      await fixture.whenStable();
      expect(title.getTitle()).toBe('Quotes (1)');
    });
  });
});
