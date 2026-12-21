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
      expect(el().querySelector('[role="status"]')?.textContent).toContain('Loading');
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
