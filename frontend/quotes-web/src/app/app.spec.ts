import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';

import { App } from './app';
import { appConfig } from './app.config';
import { routes } from './app.routes';
import { Auth } from './core/auth/auth';
import { QuotesStore } from './features/quotes/data/quotes-store';

describe('App', () => {
  function configure(): void {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
  }

  async function visit(url: string): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function signIn(): void {
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/auth/login')
      .flush({ access_token: 'a', expires_in: 900 });
  }

  it('appConfig_onStartup_asksTheApiToRestoreTheSession', () => {
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });

    TestBed.inject(HttpTestingController).expectOne('/api/auth/refresh');
  });

  it('route_quotes_showsTheQuoteListWithoutSigningIn', async () => {
    configure();
    const el = await visit('/quotes');

    expect(el.querySelector('app-quote-list')).not.toBeNull();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/quotes');
  });

  it('route_quoteList_rendersOneHeaderAboveTheScrollArea', async () => {
    configure();
    const el = await visit('/quotes');
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/quotes');

    expect(el.querySelectorAll('app-header')).toHaveLength(1);
    expect(el.querySelector('main app-header')).toBeNull();
    expect(el.querySelector('app-header a.back-link')).toBeNull();
  });

  it('route_quoteDetail_showsBackToQuotesBelowTheHeader', async () => {
    configure();
    const el = await visit('/quotes/1');
    TestBed.inject(HttpTestingController).expectOne('/api/quotes/1');

    expect(el.querySelector('app-header a.back-link')).toBeNull();
    expect(el.querySelector('main a.detail__back')?.getAttribute('href')).toBe('/');
  });

  it('route_login_showsTheLoginPageWithoutTheHeader', async () => {
    configure();
    const el = await visit('/login');

    expect(el.querySelector('app-login')).not.toBeNull();
    expect(el.querySelector('app-header')).toBeNull();
  });

  it('route_quoteDetailSignedOut_showsTheQuoteWithoutSigningIn', async () => {
    configure();
    const el = await visit('/quotes/1');

    expect(TestBed.inject(Router).url).toBe('/quotes/1');
    expect(el.querySelector('app-quote-detail')).not.toBeNull();
    expect(el.querySelector('app-login')).toBeNull();
    const request = TestBed.inject(HttpTestingController).expectOne('/api/quotes/1');
    expect(request.request.headers.has('Authorization')).toBe(false);
  });

  it('route_quoteDetailSignedIn_bindsTheParamAndLoadsThatQuote', async () => {
    configure();
    signIn();
    const el = await visit('/quotes/7');

    expect(TestBed.inject(Router).url).toBe('/quotes/7');
    expect(el.querySelector('app-quote-detail')).not.toBeNull();
    TestBed.inject(HttpTestingController).expectOne('/api/quotes/7');
  });

  it('route_newQuoteSignedOut_endsOnLoginWithReturnUrlAndNoForm', async () => {
    configure();
    const fixture = TestBed.createComponent(App);
    const el = fixture.nativeElement as HTMLElement;
    const navigation = TestBed.inject(Router).navigateByUrl('/quotes/new');
    await vi.waitFor(() =>
      TestBed.inject(HttpTestingController)
        .expectOne('/api/auth/refresh')
        .flush(null, { status: 204, statusText: 'No Content' }),
    );
    await navigation;
    await fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Fquotes%2Fnew');
    expect(el.querySelector('app-login')).not.toBeNull();
    expect(el.querySelector('app-quote-form')).toBeNull();
  });

  it('route_newQuoteSignedIn_showsTheFormPageAndIsNotReadAsAQuoteId', async () => {
    configure();
    signIn();
    const el = await visit('/quotes/new');

    expect(TestBed.inject(Router).url).toBe('/quotes/new');
    expect(el.querySelector('app-quote-new app-quote-form')).not.toBeNull();
    expect(el.querySelector('app-quote-detail')).toBeNull();
    TestBed.inject(HttpTestingController).expectNone('/api/quotes/new');
  });

  it.each([['/collections'], ['/collections/new'], ['/collections/3']])(
    'route_collectionsSignedOut_endsOnLoginWithReturnUrl (%s)',
    async (url) => {
      configure();
      const fixture = TestBed.createComponent(App);
      const navigation = TestBed.inject(Router).navigateByUrl(url);
      await vi.waitFor(() =>
        TestBed.inject(HttpTestingController)
          .expectOne('/api/auth/refresh')
          .flush(null, { status: 204, statusText: 'No Content' }),
      );
      await navigation;
      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toBe(`/login?returnUrl=${encodeURIComponent(url)}`);
      TestBed.inject(HttpTestingController).expectNone((r) => r.url.startsWith('/api/collections'));
    },
  );

  it.each([
    ['/collections', 'app-collection-list', '/api/collections'],
    ['/collections/3', 'app-collection-detail', '/api/collections/3'],
  ])('route_collectionsSignedIn_loadsThePage (%s)', async (url, selector, request) => {
    configure();
    signIn();
    const el = await visit(url);

    expect(el.querySelector(selector)).not.toBeNull();
    TestBed.inject(HttpTestingController).expectOne(request);
  });

  it('route_newCollectionSignedIn_showsTheFormAndIsNotReadAsAnId', async () => {
    configure();
    signIn();
    const el = await visit('/collections/new');

    expect(el.querySelector('app-collection-new')).not.toBeNull();
    expect(el.querySelector('app-collection-detail')).toBeNull();
    TestBed.inject(HttpTestingController).expectNone((r) => r.url.startsWith('/api/collections'));
  });

  it('newQuote_savedSuccessfully_endsOnTheListWithTheNoticeAndFocusedHeading', async () => {
    configure();
    signIn();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    const el = fixture.nativeElement as HTMLElement;
    document.body.appendChild(el);
    await TestBed.inject(Router).navigateByUrl('/quotes/new');
    await fixture.whenStable();

    const author = el.querySelector('#quote-author') as HTMLInputElement;
    const text = el.querySelector('#quote-text') as HTMLTextAreaElement;
    author.value = 'Ada';
    author.dispatchEvent(new Event('input'));
    text.value = 'Hello';
    text.dispatchEvent(new Event('input'));
    (el.querySelector('.quote-form button[type="submit"]') as HTMLButtonElement).click();
    http
      .expectOne((r) => r.method === 'POST' && r.url === '/api/quotes')
      .flush(
        { id: 12, author: 'Ada', text: 'Hello', createdAtUtc: '2026-01-01T00:00:00Z' },
        { status: 201, statusText: 'Created' },
      );
    await fixture.whenStable();
    const focused = document.activeElement;
    el.remove();

    expect(TestBed.inject(Router).url).toBe('/');
    expect(el.querySelector('app-quote-new')).toBeNull();
    expect(el.querySelector('main app-toast [role="status"]')?.textContent?.trim()).toBe(
      'Quote added successfully',
    );
    expect(focused).toBe(el.querySelector('#quotes-heading'));
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/quotes');
  });

  it('newQuote_saveFails_staysOnTheFormWithAFriendlyErrorAndNoNotice', async () => {
    configure();
    signIn();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    const el = fixture.nativeElement as HTMLElement;
    await TestBed.inject(Router).navigateByUrl('/quotes/new');
    await fixture.whenStable();

    const author = el.querySelector('#quote-author') as HTMLInputElement;
    const text = el.querySelector('#quote-text') as HTMLTextAreaElement;
    author.value = 'Ada';
    author.dispatchEvent(new Event('input'));
    text.value = 'Hello';
    text.dispatchEvent(new Event('input'));
    (el.querySelector('.quote-form button[type="submit"]') as HTMLButtonElement).click();
    http
      .expectOne((r) => r.method === 'POST' && r.url === '/api/quotes')
      .flush('SQL exploded', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/quotes/new');
    expect(el.querySelector('.quote-form [role="alert"]')).not.toBeNull();
    expect(el.textContent).not.toContain('SQL exploded');
    expect(author.value).toBe('Ada');
    expect(TestBed.inject(QuotesStore).takeNotice()).toBe('');
  });

  it('route_quoteDetailWithTextId_stillShowsTheInvalidLinkPage', async () => {
    configure();
    const el = await visit('/quotes/abc');

    expect(el.querySelector('app-quote-detail [role="alert"]')?.textContent).toContain(
      "That quote link isn't valid.",
    );
    TestBed.inject(HttpTestingController).expectNone(() => true);
  });
});
