import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { CollectionsApi } from './collections-api';

describe('CollectionsApi', () => {
  let api: CollectionsApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(CollectionsApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('list_called_getsTheCollections', () => {
    let received: unknown;
    api.list().subscribe((collections) => (received = collections));

    const req = http.expectOne('/api/collections');
    expect(req.request.method).toBe('GET');
    req.flush([{ id: 3, name: 'Favourites', quoteIds: [7] }]);
    expect(received).toEqual([{ id: 3, name: 'Favourites', quoteIds: [7] }]);
  });

  it('get_idGiven_getsThatCollection', () => {
    api.get(3).subscribe();

    expect(http.expectOne('/api/collections/3').request.method).toBe('GET');
  });

  it('create_entityReturned_keepsOnlyIdAndNameAsAnEmptyCollection', () => {
    let received: unknown;
    api.create('Favourites').subscribe((collection) => (received = collection));

    const req = http.expectOne('/api/collections');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Favourites' });
    req.flush({ id: 3, name: 'Favourites', ownerId: 'x', version: 0, items: [] });
    expect(received).toEqual({ id: 3, name: 'Favourites', quoteIds: [] });
  });

  it('delete_idGiven_deletesThatCollection', () => {
    api.delete(3).subscribe();

    expect(http.expectOne('/api/collections/3').request.method).toBe('DELETE');
  });

  it('addQuote_idsGiven_postsTheQuoteId', () => {
    api.addQuote(3, 7).subscribe();

    const req = http.expectOne('/api/collections/3/items');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ quoteId: 7 });
  });

  it('removeQuote_idsGiven_deletesThatItem', () => {
    api.removeQuote(3, 7).subscribe();

    expect(http.expectOne('/api/collections/3/items/7').request.method).toBe('DELETE');
  });
});
