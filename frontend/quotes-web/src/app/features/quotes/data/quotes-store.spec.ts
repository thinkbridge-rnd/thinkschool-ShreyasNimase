import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Auth } from '../../../core/auth/auth';
import { fakeToken } from '../../../core/auth/fake-token';
import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Quote } from './quote.model';
import { QuotesStore } from './quotes-store';

const quotes: Quote[] = [
  { id: 1, author: 'Ada Lovelace', text: 'The engine weaves patterns.', createdAtUtc: '2026-01-01T00:00:00Z' },
  { id: 2, author: 'Alan Turing', text: 'We can only see a short distance ahead.', createdAtUtc: '2026-01-02T00:00:00Z' },
  { id: 3, author: 'Grace Hopper', text: 'A ship in port is safe.', createdAtUtc: '2026-01-03T00:00:00Z' },
];

function makeQuotes(from: number, count: number): Quote[] {
  return Array.from({ length: count }, (_, i) => ({
    id: from + i,
    author: `Author ${from + i}`,
    text: `Text ${from + i}`,
    createdAtUtc: '2026-01-01T00:00:00',
  }));
}

// More matches than any test loads, so only a short page ends the list.
const moreToCome = { headers: { 'X-Total-Count': '100' } };

describe('QuotesStore', () => {
  let store: QuotesStore;
  let http: HttpTestingController;

  function setup(): QuotesStore {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(QuotesStore);
    return store;
  }

  function pageRequest(page: number) {
    return http.expectOne(
      (r) =>
        r.url === '/api/quotes' &&
        r.params.get('page') === String(page) &&
        r.params.get('size') === '12',
    );
  }

  afterEach(() => http.verify());

  describe('my quotes', () => {
    function signIn(sub: string): void {
      TestBed.inject(Auth).signIn('someone@quotes.local', 'pw').subscribe();
      http
        .expectOne('/api/auth/login')
        .flush({ access_token: fakeToken('someone@quotes.local', sub), expires_in: 900 });
      TestBed.tick();
    }

    function mineRequest(page: number) {
      return http.expectOne(
        (r) => r.url === '/api/quotes/mine' && r.params.get('page') === String(page),
      );
    }

    function showingMine(): void {
      setup();
      signIn('user-1');
      store.ensureLoaded();
      pageRequest(1).flush(quotes);
      store.setMine(true);
    }

    it('setMine_on_clearsTheListAndLoadsOnlyMineIncludingMorePages', () => {
      showingMine();
      expect(store.quotes()).toEqual([]);
      expect(store.status()).toBe('loading');

      mineRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();
      mineRequest(2).flush(makeQuotes(13, 3), moreToCome);

      expect(store.mine()).toBe(true);
      expect(store.quotes()).toHaveLength(15);
    });

    it('setMine_offBeforeTheAnswer_cancelsItAndLoadsAll', () => {
      showingMine();
      const older = mineRequest(1);

      store.setMine(false);

      expect(older.cancelled).toBe(true);
      pageRequest(1).flush(quotes);
      expect(store.quotes()).toEqual(quotes);
    });

    it('setMine_sameValue_sendsNothing', () => {
      setup();
      store.setMine(false);
      http.expectNone(() => true);
    });

    it('setMine_withASearch_keepsTheTerm', () => {
      setup();
      signIn('user-1');
      store.setQuery('ada');

      store.setMine(true);

      const req = mineRequest(1);
      expect(req.request.params.get('search')).toBe('ada');
      req.flush([]);
    });

    it('signOut_whileShowingMine_dropsThemAndLoadsAll', () => {
      showingMine();
      mineRequest(1).flush([quotes[0]]);

      TestBed.inject(Auth).signOut();
      TestBed.tick();

      expect(store.mine()).toBe(false);
      expect(store.quotes()).toEqual([]);
      pageRequest(1).flush(quotes);
      http.expectOne('/api/auth/logout').flush(null);
    });

    it('signIn_asSomeoneElse_dropsTheFirstUsersQuotes', () => {
      showingMine();
      mineRequest(1).flush([quotes[0]]);

      signIn('user-2');

      expect(store.mine()).toBe(false);
      expect(store.quotes()).toEqual([]);
      pageRequest(1).flush(quotes);
    });

    it('refresh_sameUser_keepsMine', () => {
      showingMine();
      mineRequest(1).flush([quotes[0]]);

      signIn('user-1');

      expect(store.mine()).toBe(true);
      expect(store.quotes()).toEqual([quotes[0]]);
    });
  });

  describe('search', () => {
    function searchRequest(term: string, page = 1) {
      return http.expectOne(
        (r) => r.params.get('search') === term && r.params.get('page') === String(page),
      );
    }

    function loaded(): void {
      setup();
      vi.useFakeTimers();
      store.ensureLoaded();
      pageRequest(1).flush(makeQuotes(1, 12), { headers: { 'X-Total-Count': '45' } });
    }

    afterEach(() => vi.useRealTimers());

    it('setQuery_typing_searchesOnceAfterThePauseWithTheTrimmedTerm', () => {
      loaded();

      store.setQuery('tur');
      vi.advanceTimersByTime(299);
      store.setQuery(' turing ');
      vi.advanceTimersByTime(299);
      http.expectNone((r) => r.url === '/api/quotes');
      expect(store.searching()).toBe(true);

      vi.advanceTimersByTime(1);
      searchRequest('turing').flush([quotes[1]], { headers: { 'X-Total-Count': '1' } });

      expect(store.quotes()).toEqual([quotes[1]]);
      expect(store.total()).toBe(1);
      expect(store.term()).toBe('turing');
      expect(store.searching()).toBe(false);
    });

    it('setQuery_whileASearchIsRunning_cancelsTheOlderRequest', () => {
      loaded();
      store.setQuery('ada');
      vi.advanceTimersByTime(300);
      const older = searchRequest('ada');

      store.setQuery('grace');

      expect(older.cancelled).toBe(true);
      vi.advanceTimersByTime(300);
      searchRequest('grace').flush([quotes[2]]);
      expect(store.quotes()).toEqual([quotes[2]]);
    });

    it('loadMore_afterASearch_keepsTheTermOfTheList', () => {
      loaded();
      store.setQuery('Text');
      vi.advanceTimersByTime(300);
      searchRequest('Text').flush(makeQuotes(1, 12), { headers: { 'X-Total-Count': '15' } });

      store.loadMore();
      searchRequest('Text', 2).flush(makeQuotes(13, 3), { headers: { 'X-Total-Count': '15' } });

      expect(store.quotes()).toHaveLength(15);
      expect(store.total()).toBe(15);
    });

    it('loadMore_searchWaiting_makesNoRequest', () => {
      loaded();
      store.setQuery('Text');

      store.loadMore();

      http.expectNone((r) => r.url === '/api/quotes');
      vi.advanceTimersByTime(300);
      searchRequest('Text');
    });

    it('invalidate_withATerm_reloadKeepsTheTerm', () => {
      loaded();
      store.setQuery('ada');
      vi.advanceTimersByTime(300);
      searchRequest('ada').flush([quotes[0]]);

      store.invalidate();
      store.ensureLoaded();

      searchRequest('ada');
    });

    it('clearQuery_afterSetQuery_emptiesTheQuery', () => {
      setup();
      store.setQuery('turing');

      store.clearQuery();

      expect(store.query()).toBe('');
    });
  });

  describe('ensureLoaded', () => {
    it('ensureLoaded_nothingLoadedYet_requestsPageOne', () => {
      setup();
      expect(store.status()).toBe('idle');

      store.ensureLoaded();

      expect(store.status()).toBe('loading');
      pageRequest(1);
    });

    it('ensureLoaded_requestAlreadyRunning_doesNotStartASecondOne', () => {
      setup();
      store.ensureLoaded();
      const first = pageRequest(1);

      store.ensureLoaded();

      http.expectNone((r) => r.url === '/api/quotes');
      expect(first.cancelled).toBe(false);
    });

    it('ensureLoaded_alreadyLoaded_keepsQuotesPagesAndQueryWithoutARequest', () => {
      setup();
      store.ensureLoaded();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();
      pageRequest(2).flush(makeQuotes(13, 12), moreToCome);
      store.setQuery('Text 3');

      store.ensureLoaded();

      http.expectNone((r) => r.url === '/api/quotes');
      expect(store.quotes()).toHaveLength(24);
      expect(store.query()).toBe('Text 3');
      expect(store.status()).toBe('success');
    });

    it('ensureLoaded_lastLoadFailed_retries', () => {
      setup();
      store.ensureLoaded();
      pageRequest(1).flush('x', { status: 500, statusText: 'Server Error' });
      expect(store.status()).toBe('error');

      store.ensureLoaded();

      expect(store.status()).toBe('loading');
      pageRequest(1).flush(quotes);
      expect(store.status()).toBe('success');
      expect(store.quotes()).toEqual(quotes);
    });
  });

  describe('load', () => {
    it('load_requestFails_setsFriendlyErrorWithoutServerText', () => {
      setup();
      store.load();
      pageRequest(1).flush('SQL exploded: secret internals', {
        status: 500,
        statusText: 'Server Error',
      });

      expect(store.status()).toBe('error');
      expect(store.loadError()).toContain('Something went wrong on our side.');
      expect(store.loadError()).not.toContain('SQL exploded');
    });

    it('load_calledTwice_cancelsOlderRequestAndKeepsNewerResult', () => {
      setup();
      store.load();
      const first = http.expectOne((r) => r.url === '/api/quotes');

      store.load();
      const second = http.expectOne((r) => r.url === '/api/quotes');

      expect(first.cancelled).toBe(true);
      second.flush([quotes[0]]);

      expect(store.quotes()).toEqual([quotes[0]]);
      expect(store.status()).toBe('success');
    });
  });

  describe('paging', () => {
    it('load_fullFirstPage_hasMore', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      expect(store.hasMore()).toBe(true);
    });

    it('load_shortFirstPage_hasNoMore', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 5));

      expect(store.hasMore()).toBe(false);
    });

    it('load_fullFirstPageHoldingEveryMatch_hasNoMore', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), { headers: { 'X-Total-Count': '12' } });

      expect(store.hasMore()).toBe(false);
    });

    it('loadMore_fullPageReachingTheTotal_hasNoMore', () => {
      const total = { headers: { 'X-Total-Count': '24' } };
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), total);
      expect(store.hasMore()).toBe(true);

      store.loadMore();
      pageRequest(2).flush(makeQuotes(13, 12), total);

      expect(store.hasMore()).toBe(false);
    });

    it('loadMore_called_requestsNextPageAndAppends', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      expect(store.loadingMore()).toBe(true);
      pageRequest(2).flush(makeQuotes(13, 6), moreToCome);

      expect(store.quotes()).toHaveLength(18);
      expect(store.quotes()[0].text).toBe('Text 1');
      expect(store.quotes()[17].text).toBe('Text 18');
      expect(store.loadingMore()).toBe(false);
      expect(store.hasMore()).toBe(false);
    });

    it('loadMore_emptyPageAfterFullPage_hasNoMore', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      pageRequest(2).flush([]);

      expect(store.hasMore()).toBe(false);
      expect(store.quotes()).toHaveLength(12);
    });

    it('loadMore_calledWhileLoading_makesOnlyOneRequest', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      store.loadMore();

      pageRequest(2);
    });

    it('loadMore_loadInFlight_makesNoRequest', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.load();

      store.loadMore();

      http.expectNone((r) => r.params.get('page') === '2');
      expect(store.loadingMore()).toBe(false);
      pageRequest(1);
    });

    it('loadMore_requestFails_keepsQuotesAndRetryRequestsSamePage', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      pageRequest(2).flush('SQL exploded', { status: 500, statusText: 'Server Error' });

      expect(store.quotes()).toHaveLength(12);
      expect(store.status()).toBe('success');
      expect(store.moreError()).toContain('Something went wrong on our side.');
      expect(store.moreError()).not.toContain('SQL exploded');

      store.loadMore();
      pageRequest(2).flush(makeQuotes(13, 3), moreToCome);

      expect(store.quotes()).toHaveLength(15);
      expect(store.moreError()).toBe('');
    });

    it('load_refreshWhileLoadingMore_cancelsItAndResetsToPageOne', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      const more = pageRequest(2);

      store.load();
      expect(more.cancelled).toBe(true);
      pageRequest(1).flush(makeQuotes(100, 3));

      expect(store.quotes().map((q) => q.id)).toEqual([100, 101, 102]);
      expect(store.loadingMore()).toBe(false);
      expect(store.hasMore()).toBe(false);
    });

    it('loadMore_pageRepeatsKnownId_doesNotShowItTwice', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);

      store.loadMore();
      pageRequest(2).flush(makeQuotes(12, 3), moreToCome);

      expect(store.quotes().map((q) => q.id)).toEqual(Array.from({ length: 14 }, (_, i) => i + 1));
    });

    it('loadMore_afterRefresh_requestsPageTwoAgain', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();
      pageRequest(2).flush(makeQuotes(13, 12), moreToCome);

      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();

      pageRequest(2);
    });
  });

  describe('invalidate', () => {
    it('invalidate_loadedList_nextEnsureLoadedReloadsPageOne', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();
      pageRequest(2).flush(makeQuotes(13, 12), moreToCome);

      store.invalidate();
      expect(store.status()).toBe('idle');
      expect(store.quotes()).toHaveLength(24);
      http.expectNone((r) => r.url === '/api/quotes');

      store.ensureLoaded();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      expect(store.status()).toBe('success');
      expect(store.quotes()).toHaveLength(12);
    });

    it('invalidate_loadMoreInFlight_cancelsItAndClearsLoadingMore', () => {
      setup();
      store.load();
      pageRequest(1).flush(makeQuotes(1, 12), moreToCome);
      store.loadMore();
      const more = pageRequest(2);

      store.invalidate();

      expect(more.cancelled).toBe(true);
      expect(store.loadingMore()).toBe(false);
      expect(store.status()).toBe('idle');
    });

    it('invalidate_loadInFlight_cancelsItAndNextEnsureLoadedStartsAgain', () => {
      setup();
      store.load();
      const pending = pageRequest(1);

      store.invalidate();
      expect(pending.cancelled).toBe(true);
      expect(store.status()).toBe('idle');

      store.ensureLoaded();
      pageRequest(1);
    });
  });

  describe('list position', () => {
    it('markOpened_id_remembersTheLastOpenedQuote', () => {
      setup();
      store.markOpened(2);
      store.markOpened(5);

      expect(store.lastOpenedId()).toBe(5);
    });

    it('takeScroll_afterSave_returnsItOnceThenZero', () => {
      setup();
      store.saveScroll(480);

      expect(store.takeScroll()).toBe(480);
      expect(store.takeScroll()).toBe(0);
    });
  });

  describe('notice', () => {
    it('takeNotice_afterShowNotice_returnsItOnceThenEmpty', () => {
      setup();
      expect(store.takeNotice()).toBe('');

      store.showNotice('Quote #7 added.');

      expect(store.takeNotice()).toBe('Quote #7 added.');
      expect(store.takeNotice()).toBe('');
    });
  });
});
