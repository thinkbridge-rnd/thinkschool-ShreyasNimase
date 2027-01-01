import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { fakeToken } from '../../../core/auth/fake-token';
import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Quote, QuoteDetails } from '../data/quote.model';
import { QuotesStore } from '../data/quotes-store';
import { parseUtc } from '../data/parse-utc';
import { QuoteDetail } from './quote-detail';

const quoteA: QuoteDetails = {
  ownerId: 'user-1',
  id: 1,
  author: 'Ada Lovelace',
  text: 'The engine weaves patterns.',
  createdAtUtc: '2026-01-01T00:00:00Z',
};
const quoteB: QuoteDetails = {
  ownerId: 'user-1',
  id: 2,
  author: 'Alan Turing',
  text: 'We can only see a short distance ahead.',
  createdAtUtc: '2026-01-02T00:00:00Z',
};

describe('QuoteDetail', () => {
  let fixture: ComponentFixture<QuoteDetail>;
  let http: HttpTestingController;

  function setup(): QuoteDetail {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteDetail);
    return fixture.componentInstance;
  }

  function seedStore(data: Quote[]): void {
    TestBed.inject(QuotesStore).ensureLoaded();
    http.expectOne((r) => r.url === '/api/quotes').flush(data);
  }

  async function open(id: string): Promise<void> {
    fixture.componentRef.setInput('quoteId', id);
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function statusEl(): HTMLElement | null {
    return el().querySelector('.detail__status');
  }

  function alertEl(): HTMLElement | null {
    return el().querySelector('[role="alert"]');
  }

  function retryButton(): HTMLButtonElement | null {
    return alertEl()?.querySelector('button') ?? null;
  }

  afterEach(() => http.verify());

  it.each([['abc'], ['0'], ['-1'], ['1.5']])(
    'render_invalidParam_showsFriendlyMessageAndSendsNoRequest (%s)',
    async (raw) => {
      const cmp = setup();
      await open(raw);

      expect(cmp.state().status).toBe('invalid');
      expect(alertEl()?.textContent).toContain("That quote link isn't valid.");
      expect(retryButton()).toBeNull();
      expect(el().querySelector('blockquote')).toBeNull();
      http.expectNone(() => true);
    },
  );

  it('render_requestPending_showsLoadingInStatusElement', async () => {
    const cmp = setup();
    await open('1');

    expect(cmp.state().status).toBe('loading');
    expect(statusEl()?.textContent).toContain('Loading quote');
    http.expectOne('/api/quotes/1');
  });

  it('render_requestPendingAndQuoteInStore_showsStoreTextAndAuthorWhileLoading', async () => {
    const cmp = setup();
    seedStore([quoteA]);
    await open('1');

    expect(cmp.state().status).toBe('loading');
    expect(statusEl()?.textContent).toContain('Loading quote');
    expect(el().querySelector('blockquote')?.textContent).toContain(quoteA.text);
    expect(el().querySelector('.detail__author')?.textContent?.trim()).toBe('Ada Lovelace');
    expect(el().querySelector('.detail__card')?.getAttribute('style')).toContain(
      'view-transition-name: quote-1',
    );
    http.expectOne('/api/quotes/1');
  });

  it('render_storePreviewThen404_replacesPreviewWithNotFound', async () => {
    const cmp = setup();
    seedStore([quoteA]);
    await open('1');

    http.expectOne('/api/quotes/1').flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(cmp.state().status).toBe('notFound');
    expect(alertEl()?.textContent).toContain("couldn't find that");
    expect(el().querySelector('blockquote')).toBeNull();
    expect(el().textContent).not.toContain(quoteA.text);
  });

  it('render_storePreviewThen500_replacesPreviewWithError', async () => {
    const cmp = setup();
    seedStore([quoteA]);
    await open('1');

    http.expectOne('/api/quotes/1').flush('x', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(cmp.state().status).toBe('error');
    expect(el().querySelector('blockquote')).toBeNull();
    expect(el().textContent).not.toContain(quoteA.text);
  });

  it('render_requestSucceeds_showsQuoteAndKeepsStatusElementInDom', async () => {
    const cmp = setup();
    await open('1');
    const statusBefore = statusEl();

    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteA });
    expect(el().textContent).toContain(quoteA.text);
    expect(el().textContent).toContain(quoteA.author);
    // Same element, only its text changed, so screen readers announce it.
    expect(statusEl()).toBe(statusBefore);
    expect(statusEl()?.textContent).toContain('Quote loaded');
    expect(alertEl()).toBeNull();
  });

  it('parseUtc_valueWithoutZone_isTreatedAsUtc', () => {
    expect(parseUtc('2026-12-21T04:42:35.5394131').toISOString()).toBe('2026-12-21T04:42:35.539Z');
  });

  it('parseUtc_valueWithZoneOrOffset_keepsTheSameInstant', () => {
    expect(parseUtc('2026-12-21T04:42:35Z').toISOString()).toBe('2026-12-21T04:42:35.000Z');
    expect(parseUtc('2026-12-21T10:12:35+05:30').toISOString()).toBe('2026-12-21T04:42:35.000Z');
  });

  it('render_quoteLoaded_showsIdTextAuthorAndCreatedTime', async () => {
    const cmp = setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush({ ...quoteA, createdAtUtc: '2026-01-01T00:00:00' });
    await fixture.whenStable();

    const text = el().textContent ?? '';
    expect(el().querySelector('blockquote')?.textContent).toContain(quoteA.text);
    expect(el().querySelector('.detail__author')?.textContent?.trim()).toBe('Ada Lovelace');
    expect(text).toContain('ID: 1');
    // Same instant whatever the time zone of the machine running the test.
    expect(el().querySelector('time')?.getAttribute('datetime')).toBe('2026-01-01T00:00:00.000Z');
    expect(cmp.createdAt()?.toISOString()).toBe('2026-01-01T00:00:00.000Z');
    expect(el().querySelector('time')?.textContent?.trim()).not.toBe('');
  });

  it('render_quoteLoaded_setsDocumentTitleFromAuthor', async () => {
    setup();
    await open('1');
    expect(TestBed.inject(Title).getTitle()).toBe('Quote');

    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(TestBed.inject(Title).getTitle()).toBe('Quote by Ada Lovelace');
  });

  it('render_page_focusesHeading', async () => {
    setup();
    document.body.appendChild(el());
    await open('1');
    http.expectOne('/api/quotes/1');

    expect(document.activeElement).toBe(el().querySelector('h1'));
    el().remove();
  });

  it('render_apiReturns404_showsNotFoundMessageWithoutRetry', async () => {
    const cmp = setup();
    await open('99');

    http.expectOne('/api/quotes/99').flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(cmp.state().status).toBe('notFound');
    expect(alertEl()?.textContent).toContain("couldn't find that");
    expect(retryButton()).toBeNull();
  });

  function copyButton(): HTMLButtonElement | null {
    return el().querySelector<HTMLButtonElement>('button.detail__copy');
  }

  function toastText(): string {
    return el().querySelector('.toast__message')?.textContent?.trim() ?? '';
  }

  // jsdom has no clipboard, so each test supplies one and removes it again.
  async function clickCopy(writeText: (text: string) => Promise<void>): Promise<void> {
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    copyButton()?.click();
    await fixture.whenStable();
    Reflect.deleteProperty(navigator, 'clipboard');
  }

  it('render_page_showsBackLinkAndBreadcrumb', async () => {
    setup();
    await open('7');
    http.expectOne('/api/quotes/7');

    expect(el().querySelector('a.detail__back')?.getAttribute('href')).toBe('/');
    expect(el().querySelector('.detail__crumbs')?.textContent?.trim()).toBe(
      'Quotes / Detail / Quote #7',
    );
  });

  it('render_storePreview_hasNoCopyButtonYet', async () => {
    setup();
    seedStore([quoteA]);
    await open('1');
    http.expectOne('/api/quotes/1');

    expect(copyButton()).toBeNull();
  });

  it('copy_clicked_writesTextAndAuthorAndConfirms', async () => {
    setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();
    const writeText = vi.fn().mockResolvedValue(undefined);

    await clickCopy(writeText);

    expect(writeText).toHaveBeenCalledExactlyOnceWith(
      '“The engine weaves patterns.” — Ada Lovelace',
    );
    expect(toastText()).toBe('Quote copied.');
    expect(el().querySelector('.toast--notice')).toBeNull();
  });

  it('copy_clipboardRefuses_showsANoticeNotASuccess', async () => {
    setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    await clickCopy(() => Promise.reject(new Error('denied')));

    expect(toastText()).toContain("Couldn't copy the quote.");
    expect(el().querySelector('.toast--notice')).not.toBeNull();
  });

  it('render_apiReturns500_showsFriendlyErrorWithRetryAndHidesServerText', async () => {
    const cmp = setup();
    await open('1');

    http
      .expectOne('/api/quotes/1')
      .flush('SQL exploded: secret internals', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(cmp.state().status).toBe('error');
    expect(alertEl()?.textContent).toContain('Something went wrong on our side.');
    expect(alertEl()?.textContent).not.toContain("couldn't find");
    expect(retryButton()?.textContent).toContain('Try again');
    expect(el().textContent).not.toContain('SQL exploded');
  });

  it('retry_afterError_requestsAgainAndShowsQuote', async () => {
    const cmp = setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush('x', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    retryButton()?.click();
    await fixture.whenStable();

    expect(cmp.state().status).toBe('loading');
    expect(alertEl()).toBeNull();
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(cmp.state().status).toBe('success');
    expect(el().textContent).toContain(quoteA.text);
  });

  it('render_returningFromCreateCollection_showsItsToastOnce', async () => {
    setup();
    fixture.destroy();
    TestBed.inject(QuotesStore).showNotice('Added to “Favourites”.');
    fixture = TestBed.createComponent(QuoteDetail);
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(toastText()).toBe('Added to “Favourites”.');
    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('');
  });

  it('addToCollection_signedOut_isNotShown', async () => {
    setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(el().querySelector('app-add-to-collection')).toBeNull();
  });

  it('addToCollection_quoteAdded_showsTheSuccessToast', async () => {
    setup();
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: fakeToken('ada@quotes.local'), expires_in: 900 });
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    el().querySelector<HTMLButtonElement>('.add__toggle')?.click();
    http.expectOne('/api/collections').flush([{ id: 3, name: 'Favourites', quoteIds: [] }]);
    await fixture.whenStable();
    el().querySelector<HTMLButtonElement>('.add__choice')?.click();
    const request = http.expectOne('/api/collections/3/items');
    request.flush({});
    await fixture.whenStable();

    expect(request.request.body).toEqual({ quoteId: 1 });
    expect(toastText()).toBe('Added to “Favourites”.');
    expect(el().querySelector('.toast--notice')).toBeNull();
  });

  it('open_bWhileAPending_cancelsARequestAndShowsOnlyB', async () => {
    const cmp = setup();
    await open('1');
    const requestA = http.expectOne('/api/quotes/1');

    await open('2');
    const requestB = http.expectOne('/api/quotes/2');

    expect(requestA.cancelled).toBe(true);
    expect(requestB.cancelled).toBe(false);

    requestB.flush(quoteB);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteB });
    expect(el().textContent).toContain(quoteB.text);
    expect(el().textContent).not.toContain(quoteA.text);
  });

  it('open_switchFromLoadedAToB_hidesATextImmediately', async () => {
    const cmp = setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();
    expect(el().textContent).toContain(quoteA.text);

    fixture.componentRef.setInput('quoteId', '2');
    // Before any effect or request has run: the state is already derived from the new id.
    expect(cmp.state().status).toBe('loading');

    await fixture.whenStable();
    expect(el().textContent).not.toContain(quoteA.text);
    expect(el().textContent).not.toContain(quoteA.author);
    expect(statusEl()?.textContent).toContain('Loading quote');
    http.expectOne('/api/quotes/2');
  });

  it('open_afterAFailedRequest_laterIdStillWorks', async () => {
    const cmp = setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush('x', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(cmp.state().status).toBe('error');

    await open('2');
    http.expectOne('/api/quotes/2').flush(quoteB);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteB });
    expect(alertEl()).toBeNull();
  });

  it('open_validIdAfterInvalidParam_loadsTheQuote', async () => {
    const cmp = setup();
    await open('abc');
    expect(cmp.state().status).toBe('invalid');

    await open('2');
    http.expectOne('/api/quotes/2').flush(quoteB);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteB });
    expect(alertEl()).toBeNull();
  });

  function signIn(): void {
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: fakeToken('ada@quotes.local'), expires_in: 900 });
  }

  function button(selector: string): HTMLButtonElement | null {
    return el().querySelector<HTMLButtonElement>(selector);
  }

  async function click(selector: string): Promise<void> {
    button(selector)?.click();
    await fixture.whenStable();
  }

  async function openSignedIn(): Promise<void> {
    setup();
    signIn();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();
  }

  function spyOnNavigate() {
    return vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  }

  function dialog(): HTMLDialogElement | null {
    return el().querySelector<HTMLDialogElement>('dialog');
  }

  // jsdom has no showModal. The browser also moves focus and traps it, which can't be tested here.
  beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
      this.open = true;
    };
  });

  afterEach(() => Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal'));

  function deleteError(): Element | null {
    return el().querySelector('.detail__delete-error');
  }

  it('render_signedOut_hasNoDeleteButton', async () => {
    setup();
    await open('1');
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    expect(button('.detail__delete')).toBeNull();
  });

  it('askDelete_clickedThenCancelled_closesTheDialogSendsNothingAndReturnsFocus', async () => {
    await openSignedIn();
    document.body.appendChild(el());

    await click('.detail__delete');
    const openOnAsk = dialog()?.open;
    const question = dialog()?.querySelector('#delete-question')?.textContent;
    const firstButton = dialog()?.querySelector('button')?.textContent?.trim();
    await click('.detail__confirm-cancel');
    const focusedOnCancel = document.activeElement;
    const deleteButton = button('.detail__delete');
    el().remove();

    expect(openOnAsk).toBe(true);
    expect(question).toBe('Are you sure you want to delete this quote?');
    expect(firstButton).toBe('Cancel');
    expect(focusedOnCancel).toBe(deleteButton);
    expect(dialog()).toBeNull();
    http.expectNone('/api/quotes/1');
  });

  it('render_owner_deleteIconHasAnAccessibleName', async () => {
    await openSignedIn();

    const aria = Array.from(button('.detail__delete')?.attributes ?? [])
      .filter((a) => a.name.startsWith('aria-'))
      .map((a) => `${a.name}=${a.value}`);
    expect(aria).toEqual(['aria-label=Delete quote']);
  });

  it('render_notTheOwner_hasNoDeleteButtonButCanAddToACollection', async () => {
    setup();
    signIn();
    await open('1');
    http.expectOne('/api/quotes/1').flush({ ...quoteA, ownerId: 'user-2' });
    await fixture.whenStable();

    expect(button('.detail__delete')).toBeNull();
    expect(el().querySelector('app-add-to-collection')).not.toBeNull();
  });

  it('dialog_escapePressed_closesUnlessDeleting', async () => {
    await openSignedIn();
    const pressEscape = async () => {
      dialog()?.dispatchEvent(new Event('cancel', { cancelable: true }));
      await fixture.whenStable();
    };

    await click('.detail__delete');
    await pressEscape();
    expect(dialog()).toBeNull();

    await click('.detail__delete');
    await click('.detail__confirm-delete');
    await pressEscape();
    expect(dialog()).not.toBeNull();
    http.expectOne('/api/quotes/1');
  });

  it('confirmDelete_failsAfterTheDialogWasForcedShut_reopensItWithTheError', async () => {
    await openSignedIn();
    await click('.detail__delete');
    await click('.detail__confirm-delete');
    dialog()?.removeAttribute('open');

    http.expectOne('/api/quotes/1').flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(dialog()?.open).toBe(true);
    expect(dialog()?.contains(deleteError())).toBe(true);
  });

  it('confirmDelete_clickedTwice_sendsOneRequest', async () => {
    await openSignedIn();
    await click('.detail__delete');

    await click('.detail__confirm-delete');
    await click('.detail__confirm-delete');
    await click('.detail__confirm-cancel');

    const req = http.expectOne('/api/quotes/1');
    expect(req.request.method).toBe('DELETE');
    expect(button('.detail__confirm-delete')?.getAttribute('aria-disabled')).toBe('true');
    expect(statusEl()?.textContent).toContain('Deleting quote');
  });

  it.each([
    [204, 'No Content'],
    [404, 'Not Found'],
  ])('confirmDelete_quoteGone_invalidatesListAndGoesHome (%s)', async (status, statusText) => {
    await openSignedIn();
    const store = TestBed.inject(QuotesStore);
    seedStore([quoteA]);
    const navigate = spyOnNavigate();
    await click('.detail__delete');
    await click('.detail__confirm-delete');

    http.expectOne('/api/quotes/1').flush(null, { status, statusText });
    await fixture.whenStable();

    expect(store.status()).toBe('idle');
    expect(store.takeNotice()).toBe('Quote deleted.');
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/']);
  });

  it.each([
    [403, 'You can only delete quotes you added.'],
    [500, 'Something went wrong on our side. Please try again.'],
  ])('confirmDelete_refused_showsMessageAndStays (%s)', async (status, message) => {
    await openSignedIn();
    const navigate = spyOnNavigate();
    await click('.detail__delete');
    await click('.detail__confirm-delete');

    http.expectOne('/api/quotes/1').flush('secret', { status, statusText: 'Refused' });
    await fixture.whenStable();

    expect(deleteError()?.textContent?.trim()).toBe(message);
    expect(deleteError()?.getAttribute('role')).toBe('alert');
    expect(button('.detail__confirm-delete')?.getAttribute('aria-disabled')).toBe('false');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('confirmDelete_anotherQuoteOpened_doesNotCarryStateOrNavigate', async () => {
    await openSignedIn();
    const navigate = spyOnNavigate();
    await click('.detail__delete');
    await click('.detail__confirm-delete');
    const pending = http.expectOne('/api/quotes/1');

    await open('2');
    http.expectOne('/api/quotes/2').flush(quoteB);
    await fixture.whenStable();
    pending.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(dialog()).toBeNull();
    expect(button('.detail__delete')).not.toBeNull();
    expect(navigate).not.toHaveBeenCalled();
    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('');
  });

  it('confirmDelete_pageLeftBeforeResponse_reloadsListWithoutNavigating', async () => {
    await openSignedIn();
    seedStore([quoteA]);
    const navigate = spyOnNavigate();
    await click('.detail__delete');
    await click('.detail__confirm-delete');
    const pending = http.expectOne('/api/quotes/1');

    fixture.destroy();
    pending.flush(null, { status: 204, statusText: 'No Content' });

    // The list may already be on screen, so it is reloaded rather than only marked stale.
    http.expectOne((r) => r.url === '/api/quotes').flush([]);
    expect(TestBed.inject(QuotesStore).quotes()).toEqual([]);
    expect(navigate).not.toHaveBeenCalled();
  });
});
