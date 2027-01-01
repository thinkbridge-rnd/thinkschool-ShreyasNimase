import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { CollectionSummary } from '../data/collection.model';
import { AddToCollection } from './add-to-collection';

const favourites: CollectionSummary = { id: 3, name: 'Favourites', quoteIds: [] };

describe('AddToCollection', () => {
  let fixture: ComponentFixture<AddToCollection>;
  let http: HttpTestingController;
  let added: string[];

  async function setup(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AddToCollection);
    fixture.componentRef.setInput('quoteId', 7);
    added = [];
    fixture.componentInstance.added.subscribe((name) => added.push(name));
    await fixture.whenStable();
  }

  async function openWith(collections: CollectionSummary[]): Promise<void> {
    toggle().click();
    http.expectOne('/api/collections').flush(collections);
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function toggle(): HTMLButtonElement {
    return el().querySelector('.add__toggle') as HTMLButtonElement;
  }

  function choices(): HTMLButtonElement[] {
    return [...el().querySelectorAll<HTMLButtonElement>('.add__choice')];
  }

  function alertText(): string {
    return el().querySelector('[role="alert"]')?.textContent?.trim() ?? '';
  }

  afterEach(() => http.verify());

  it('render_closed_sendsNoRequest', async () => {
    await setup();

    expect(toggle().getAttribute('aria-expanded')).toBe('false');
    expect(el().querySelector('.add__panel')).toBeNull();
  });

  it('toggle_opened_showsLoadingThenTheCollections', async () => {
    await setup();
    toggle().click();
    await fixture.whenStable();
    expect(el().querySelector('[role="status"]')?.textContent).toContain('Loading');

    http.expectOne('/api/collections').flush([favourites]);
    await fixture.whenStable();

    expect(toggle().getAttribute('aria-expanded')).toBe('true');
    expect(choices().map((c) => c.textContent?.trim())).toEqual(['FavouritesAdd']);
  });

  it('toggle_noCollections_offersToCreateOneForThisQuote', async () => {
    await setup();
    await openWith([]);

    expect(el().querySelector('.add__empty')?.textContent).toContain('no collections yet');
    expect(el().querySelector('.add__create')?.getAttribute('href')).toBe(
      '/collections/new?quoteId=7',
    );
  });

  it('load_fails_showsAFriendlyErrorAndRetries', async () => {
    await setup();
    toggle().click();
    http
      .expectOne('/api/collections')
      .flush('SQL exploded', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(alertText()).toContain('Something went wrong on our side.');
    expect(el().textContent).not.toContain('SQL exploded');

    (el().querySelector('.add__retry') as HTMLButtonElement).click();
    http.expectOne('/api/collections').flush([favourites]);
    await fixture.whenStable();

    expect(alertText()).toBe('');
    expect(choices()).toHaveLength(1);
  });

  it('add_accepted_emitsTheNameClosesAndReturnsFocus', async () => {
    await setup();
    document.body.appendChild(el());
    await openWith([favourites]);

    choices()[0].click();
    http.expectOne('/api/collections/3/items').flush({});
    await fixture.whenStable();
    const focused = document.activeElement;
    el().remove();

    expect(added).toEqual(['Favourites']);
    expect(el().querySelector('.add__panel')).toBeNull();
    expect(focused).toBe(toggle());
  });

  it('add_alreadyAddedOrFull_isMarkedAndSendsNothing', async () => {
    await setup();
    const full = Array.from({ length: 50 }, (_, i) => i + 100);
    await openWith([
      { id: 1, name: 'Has it', quoteIds: [7] },
      { id: 2, name: 'Packed', quoteIds: full },
      { id: 3, name: 'One left', quoteIds: full.slice(1) },
    ]);

    expect(choices().map((c) => c.querySelector('.add__state')?.textContent)).toEqual([
      'Already added',
      'Full',
      'Add',
    ]);
    expect(choices().map((c) => c.getAttribute('aria-disabled'))).toEqual([
      'true',
      'true',
      'false',
    ]);
    choices()[0].click();
    choices()[1].click();
    http.expectNone(() => true);
  });

  it('add_clickedTwice_sendsOneRequest', async () => {
    await setup();
    await openWith([favourites]);

    choices()[0].click();
    choices()[0].click();

    http.expectOne('/api/collections/3/items');
  });

  it.each([
    [400, 'may already be in that collection, or the collection is full'],
    [404, "couldn't find that"],
    [409, 'changed somewhere else'],
  ])('add_rejectedWith%i_explainsAndReloadsTheList', async (status, message) => {
    await setup();
    await openWith([favourites]);

    choices()[0].click();
    http
      .expectOne('/api/collections/3/items')
      .flush({ detail: 'Quote 7 is raw' }, { status, statusText: 'Error' });
    http.expectOne('/api/collections').flush([{ ...favourites, quoteIds: [7] }]);
    await fixture.whenStable();

    expect(alertText()).toContain(message);
    expect(el().textContent).not.toContain('is raw');
    expect(choices()[0].textContent).toContain('Already added');
    expect(added).toEqual([]);
  });

  it('add_forbidden_explainsWithoutReloading', async () => {
    await setup();
    await openWith([favourites]);

    choices()[0].click();
    http
      .expectOne('/api/collections/3/items')
      .flush(null, { status: 403, statusText: 'Forbidden' });
    await fixture.whenStable();

    expect(alertText()).toBe("You can't use this collection.");
  });

  it('add_componentDestroyedBeforeTheAnswer_doesNotEmit', async () => {
    await setup();
    await openWith([favourites]);
    choices()[0].click();
    const request = http.expectOne('/api/collections/3/items');

    fixture.destroy();
    request.flush({});

    expect(added).toEqual([]);
  });
});
