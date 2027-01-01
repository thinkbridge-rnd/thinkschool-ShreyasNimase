import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { CollectionDetails, CollectionSummary } from './collection.model';

@Injectable({ providedIn: 'root' })
export class CollectionsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<CollectionSummary[]> {
    return this.http.get<CollectionSummary[]>('/api/collections');
  }

  get(id: number): Observable<CollectionDetails> {
    return this.http.get<CollectionDetails>(`/api/collections/${id}`);
  }

  create(name: string): Observable<CollectionSummary> {
    // The API answers with a different shape here, and a new collection is always empty.
    return this.http
      .post<{ id: number; name: string }>('/api/collections', { name })
      .pipe(map((created) => ({ id: created.id, name: created.name, quoteIds: [] })));
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`/api/collections/${id}`);
  }

  addQuote(id: number, quoteId: number): Observable<void> {
    return this.http.post(`/api/collections/${id}/items`, { quoteId }).pipe(map(() => undefined));
  }

  removeQuote(id: number, quoteId: number): Observable<void> {
    return this.http.delete<void>(`/api/collections/${id}/items/${quoteId}`);
  }
}
