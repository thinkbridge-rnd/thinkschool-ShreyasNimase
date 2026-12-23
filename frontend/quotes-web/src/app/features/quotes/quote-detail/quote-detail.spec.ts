import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Quote } from '../data/quote.model';
import { QuoteDetail, parseUtc } from './quote-detail';

const quoteA: Quote = {
  id: 1,
  author: 'Ada Lovelace',
  text: 'The engine weaves patterns.',
  createdAtUtc: '2026-01-01T00:00:00Z',
};
const quoteB: Quote = {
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
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteDetail);
    return fixture.componentInstance;
  }

  async function select(id: number | null): Promise<void> {
    fixture.componentRef.setInput('quoteId', id);
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function statusEl(): HTMLElement | null {
    return el().querySelector('[role="status"]');
  }

  function alertEl(): HTMLElement | null {
    return el().querySelector('[role="alert"]');
  }

  function retryButton(): HTMLButtonElement | null {
    return alertEl()?.querySelector('button') ?? null;
  }

  afterEach(() => http.verify());

  it('render_noSelection_showsSelectAQuoteAndMakesNoRequest', async () => {
    setup();
    await select(null);

    expect(statusEl()?.textContent).toContain('Select a quote');
    expect(el().querySelector('blockquote')).toBeNull();
  });

  it('render_requestPending_showsLoadingInStatusElement', async () => {
    const cmp = setup();
    await select(1);

    expect(cmp.state().status).toBe('loading');
    expect(statusEl()?.textContent).toContain('Loading quote');
    http.expectOne('/api/quotes/1');
  });

  it('render_requestSucceeds_showsQuoteAndKeepsStatusElementInDom', async () => {
    const cmp = setup();
    await select(1);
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
    await select(1);
    http.expectOne('/api/quotes/1').flush({ ...quoteA, createdAtUtc: '2026-01-01T00:00:00' });
    await fixture.whenStable();

    const text = el().textContent ?? '';
    expect(el().querySelector('blockquote')?.textContent).toContain(quoteA.text);
    expect(text).toContain('— Ada Lovelace');
    expect(text).toContain('Quote ID');
    expect(text).toContain('#1');
    expect(text).toContain('Created');
    // Same instant whatever the time zone of the machine running the test.
    expect(el().querySelector('time')?.getAttribute('datetime')).toBe('2026-01-01T00:00:00.000Z');
    expect(cmp.createdAt()?.toISOString()).toBe('2026-01-01T00:00:00.000Z');
    expect(el().querySelector('time')?.textContent?.trim()).not.toBe('');
  });

  it('render_apiReturns404_showsNotFoundMessageWithoutRetry', async () => {
    const cmp = setup();
    await select(99);

    http.expectOne('/api/quotes/99').flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(cmp.state().status).toBe('notFound');
    expect(alertEl()?.textContent).toContain("couldn't find that");
    expect(retryButton()).toBeNull();
  });

  it('render_apiReturns500_showsFriendlyErrorWithRetryAndHidesServerText', async () => {
    const cmp = setup();
    await select(1);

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
    await select(1);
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

  it('select_bSelectedWhileAPending_cancelsARequestAndShowsOnlyB', async () => {
    const cmp = setup();
    await select(1);
    const requestA = http.expectOne('/api/quotes/1');

    await select(2);
    const requestB = http.expectOne('/api/quotes/2');

    expect(requestA.cancelled).toBe(true);
    expect(requestB.cancelled).toBe(false);

    requestB.flush(quoteB);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteB });
    expect(el().textContent).toContain(quoteB.text);
    expect(el().textContent).not.toContain(quoteA.text);
  });

  it('select_switchFromLoadedAToB_hidesATextImmediately', async () => {
    const cmp = setup();
    await select(1);
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();
    expect(el().textContent).toContain(quoteA.text);

    fixture.componentRef.setInput('quoteId', 2);
    // Before any effect or request has run: the state is already derived from the new id.
    expect(cmp.state().status).toBe('loading');

    await fixture.whenStable();
    expect(el().textContent).not.toContain(quoteA.text);
    expect(el().textContent).not.toContain(quoteA.author);
    expect(statusEl()?.textContent).toContain('Loading quote');
    http.expectOne('/api/quotes/2');
  });

  it('select_afterAFailedRequest_laterSelectionStillWorks', async () => {
    const cmp = setup();
    await select(1);
    http.expectOne('/api/quotes/1').flush('x', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(cmp.state().status).toBe('error');

    await select(2);
    http.expectOne('/api/quotes/2').flush(quoteB);
    await fixture.whenStable();

    expect(cmp.state()).toEqual({ status: 'success', quote: quoteB });
    expect(alertEl()).toBeNull();
  });

  it('select_clearedToNull_returnsToSelectAQuote', async () => {
    const cmp = setup();
    await select(1);
    http.expectOne('/api/quotes/1').flush(quoteA);
    await fixture.whenStable();

    await select(null);

    expect(cmp.state().status).toBe('idle');
    expect(statusEl()?.textContent).toContain('Select a quote');
    expect(el().textContent).not.toContain(quoteA.text);
  });
});
