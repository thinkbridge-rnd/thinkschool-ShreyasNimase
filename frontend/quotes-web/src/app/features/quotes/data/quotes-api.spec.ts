import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { QuotesApi } from './quotes-api';

describe('QuotesApi', () => {
  it('getPage_noArguments_requestsPage1Size20', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(QuotesApi);
    const http = TestBed.inject(HttpTestingController);

    api.getPage().subscribe();

    const req = http.expectOne((r) => r.url === '/api/quotes');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('size')).toBe('20');
    req.flush([]);
    http.verify();
  });
});
