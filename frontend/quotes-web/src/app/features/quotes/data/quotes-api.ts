import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { NewQuote, Quote, QuoteDetails, QuotePage } from './quote.model';

@Injectable({ providedIn: 'root' })
export class QuotesApi {
  private readonly http = inject(HttpClient);

  getPage(page = 1, size = 12, search = '', mine = false): Observable<QuotePage> {
    let params = new HttpParams().set('page', page).set('size', size);
    if (search !== '') {
      params = params.set('search', search);
    }
    const url = mine ? '/api/quotes/mine' : '/api/quotes';
    return this.http.get<Quote[]>(url, { params, observe: 'response' }).pipe(
      map((response) => {
        const items = response.body ?? [];
        const total = response.headers.get('X-Total-Count');
        return { items, total: total === null ? items.length : Number(total) };
      }),
    );
  }

  create(quote: NewQuote): Observable<Quote> {
    return this.http.post<Quote>('/api/quotes', quote);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`/api/quotes/${id}`);
  }

  getQuote(id: number): Observable<QuoteDetails> {
    return this.http.get<QuoteDetails>(`/api/quotes/${id}`);
  }
}
