import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { QuotesApi } from './quotes-api';

describe('QuotesApi', () => {
  it('getPage_noArguments_requestsPage1Size12', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);

    api.getPage().subscribe();

    const req = http.expectOne((r) => r.url === '/api/quotes');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('size')).toBe('12');
    expect(req.request.params.has('search')).toBe(false);
    req.flush([]);
    http.verify();
  });

  it('getPage_withSearch_sendsTheTermAndReadsTheTotalHeader', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);
    let total = 0;

    api.getPage(1, 12, 'a+b & c').subscribe((page) => (total = page.total));

    const req = http.expectOne((r) => r.url === '/api/quotes');
    expect(req.request.params.get('search')).toBe('a+b & c');
    expect(req.request.urlWithParams).toContain('search=a%2Bb%20%26%20c');
    req.flush([], { headers: { 'X-Total-Count': '57' } });
    expect(total).toBe(57);
    http.verify();
  });

  it('getPage_mine_requestsTheCallersQuotesWithTheSameParameters', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);

    api.getPage(2, 12, 'ada', true).subscribe();

    const req = http.expectOne((r) => r.url === '/api/quotes/mine');
    expect(req.request.urlWithParams).toBe('/api/quotes/mine?page=2&size=12&search=ada');
    req.flush([]);
    http.verify();
  });

  it('delete_idGiven_sendsDeleteForThatQuote', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);

    api.delete(7).subscribe();

    const req = http.expectOne('/api/quotes/7');
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
    http.verify();
  });

  it('getQuote_idGiven_requestsThatQuoteById', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);
    const quote = { id: 7, author: 'Ada', text: 'Hello', createdAtUtc: '2026-01-01T00:00:00Z' };
    let received: unknown;

    api.getQuote(7).subscribe((q) => (received = q));

    const req = http.expectOne('/api/quotes/7');
    expect(req.request.method).toBe('GET');
    req.flush(quote);
    expect(received).toEqual(quote);
    http.verify();
  });
});
