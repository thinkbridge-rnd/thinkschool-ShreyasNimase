import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Quote } from './quote.model';

/** GET /api/quotes is anonymous and returns a bare array. size must be 1..100. */
@Injectable({ providedIn: 'root' })
export class QuotesApi {
  private readonly http = inject(HttpClient);

  getPage(page = 1, size = 20): Observable<Quote[]> {
    const params = new HttpParams().set('page', page).set('size', size);
    return this.http.get<Quote[]>('/api/quotes', { params });
  }

  /**
   * GET /api/quotes/{id} is anonymous. A missing or soft-deleted quote is a 404 with an empty
   * body (the same answer for both), so callers must use the status code, not the body.
   */
  getQuote(id: number): Observable<Quote> {
    return this.http.get<Quote>(`/api/quotes/${id}`);
  }
}
