import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { QuotesStore } from '../data/quotes-store';
import { CollectionNew } from './collection-new';

describe('CollectionNew', () => {
  let fixture: ComponentFixture<CollectionNew>;
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  async function setup(quoteId?: string): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(CollectionNew);
    fixture.componentRef.setInput('quoteId', quoteId);
    document.body.appendChild(el());
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function input(): HTMLInputElement {
    return el().querySelector('#new-collection-name') as HTMLInputElement;
  }

  function ariaNames(): string[] {
    return input()
      .getAttributeNames()
      .filter((name) => name.startsWith('aria-'))
      .sort();
  }

  async function submit(name: string): Promise<void> {
    input().value = name;
    input().dispatchEvent(new Event('input'));
    (el().querySelector('button[type="submit"]') as HTMLButtonElement).click();
    await fixture.whenStable();
  }

  afterEach(() => {
    el().remove();
    http.verify();
  });

  it('render_page_focusesTheHeadingAndLinksBackToTheList', async () => {
    await setup();

    expect(document.activeElement).toBe(el().querySelector('h1'));
    expect(el().querySelector('a.back-link')?.getAttribute('href')).toBe('/collections');
    expect(el().querySelector('.new__actions a')?.getAttribute('href')).toBe('/collections');
    expect(ariaNames()).toEqual(['aria-describedby', 'aria-required']);
  });

  it.each([[' ab '], ['x'.repeat(81)]])(
    'submit_nameLengthInvalid_showsTheErrorAndSendsNothing (%s)',
    async (name) => {
      await setup();
      await submit(name);

      expect(el().querySelector('#new-collection-error')?.textContent).toBe(
        'The name must be 3 to 80 characters.',
      );
      expect(ariaNames()).toEqual(['aria-describedby', 'aria-invalid', 'aria-required']);
      expect(document.activeElement).toBe(input());
      http.expectNone(() => true);
    },
  );

  it('submit_validName_createsOnceSetsNoticeAndOpensTheList', async () => {
    await setup();
    await submit('  Favourites ');
    await submit('  Favourites ');

    const request = http.expectOne('/api/collections');
    expect(request.request.body).toEqual({ name: 'Favourites' });
    request.flush({ id: 3, name: 'Favourites' }, { status: 201, statusText: 'Created' });

    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('Collection created successfully');
    expect(navigate).toHaveBeenCalledExactlyOnceWith('/collections', { replaceUrl: true });
  });

  it('submit_serverFails_keepsTheNameAndHidesServerText', async () => {
    await setup();
    await submit('Favourites');
    http
      .expectOne('/api/collections')
      .flush('SQL exploded', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Something went wrong');
    expect(el().textContent).not.toContain('SQL exploded');
    expect(input().value).toBe('Favourites');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('submit_serverRejectsTheName_showsTheNameError', async () => {
    await setup();
    await submit('Favourites');
    http
      .expectOne('/api/collections')
      .flush({ errors: { name: ['raw'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(el().querySelector('#new-collection-error')).not.toBeNull();
    expect(el().textContent).not.toContain('raw');
  });

  it('render_openedFromAQuote_linksBackToThatQuote', async () => {
    await setup('7');

    expect(el().querySelector('a.back-link')?.getAttribute('href')).toBe('/quotes/7');
    expect(el().querySelector('.new__actions a')?.getAttribute('href')).toBe('/quotes/7');
    expect(el().querySelector('.new__subtitle')?.textContent).toContain('Your quote will be added');
  });

  it('submit_openedFromAQuote_addsTheQuoteAndReturnsToIt', async () => {
    await setup('7');
    await submit('Favourites');
    http.expectOne('/api/collections').flush({ id: 3, name: 'Favourites' });
    const add = http.expectOne('/api/collections/3/items');
    expect(add.request.body).toEqual({ quoteId: 7 });
    expect(navigate).not.toHaveBeenCalled();
    add.flush({});

    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('Added to “Favourites”.');
    expect(navigate).toHaveBeenCalledExactlyOnceWith('/quotes/7', { replaceUrl: true });
  });

  it('submit_addingTheQuoteFails_retriesOnlyTheAdd', async () => {
    await setup('7');
    await submit('Favourites');
    http.expectOne('/api/collections').flush({ id: 3, name: 'Favourites' });
    http
      .expectOne('/api/collections/3/items')
      .flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain(
      "“Favourites” was created, but the quote wasn't added.",
    );
    expect(input().readOnly).toBe(true);
    expect(navigate).not.toHaveBeenCalled();

    (el().querySelector('button[type="submit"]') as HTMLButtonElement).click();
    http.expectNone('/api/collections');
    // 400: the first try did reach the server.
    http
      .expectOne('/api/collections/3/items')
      .flush(null, { status: 400, statusText: 'Bad Request' });

    expect(navigate).toHaveBeenCalledExactlyOnceWith('/quotes/7', { replaceUrl: true });
  });

  it.each([['abc'], ['-1'], ['//evil.example']])(
    'submit_invalidQuoteId_onlyCreatesTheCollection (%s)',
    async (quoteId) => {
      await setup(quoteId);
      await submit('Favourites');
      http.expectOne('/api/collections').flush({ id: 3, name: 'Favourites' });

      expect(navigate).toHaveBeenCalledExactlyOnceWith('/collections', { replaceUrl: true });
    },
  );

  it('submit_pageLeftBeforeTheAnswer_doesNotNavigate', async () => {
    await setup();
    await submit('Favourites');
    const request = http.expectOne('/api/collections');

    fixture.destroy();
    request.flush({ id: 3, name: 'Favourites' });

    expect(navigate).not.toHaveBeenCalled();
    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('');
  });
});
