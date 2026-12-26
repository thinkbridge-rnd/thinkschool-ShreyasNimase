import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { NewQuote, Quote, QuotePage } from './quote.model';

@Injectable({ providedIn: 'root' })
export class QuotesApi {
  private readonly http = inject(HttpClient);

  getPage(page = 1, size = 12, search = ''): Observable<QuotePage> {
    let params = new HttpParams().set('page', page).set('size', size);
    if (search !== '') {
      params = params.set('search', search);
    }
    return this.http.get<Quote[]>('/api/quotes', { params, observe: 'response' }).pipe(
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

  getQuote(id: number): Observable<Quote> {
    return this.http.get<Quote>(`/api/quotes/${id}`);
  }
}
