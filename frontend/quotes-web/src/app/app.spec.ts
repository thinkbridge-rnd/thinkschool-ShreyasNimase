import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';

import { App } from './app';
import { routes } from './app.routes';
import { Auth } from './core/auth/auth';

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
      .flush({ access_token: 'a', refresh_token: 'r', expires_in: 900 });
  }

  it('route_quotes_showsTheQuoteListWithoutSigningIn', async () => {
    configure();
    const el = await visit('/quotes');

    expect(el.querySelector('app-quote-list')).not.toBeNull();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/quotes');
  });

  it('route_login_showsTheLoginPage', async () => {
    configure();
    const el = await visit('/login');

    expect(el.querySelector('app-login')).not.toBeNull();
  });

  it('route_quoteDetailSignedOut_endsOnLoginWithReturnUrl', async () => {
    configure();
    const el = await visit('/quotes/1');

    expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Fquotes%2F1');
    expect(el.querySelector('app-login')).not.toBeNull();
    expect(el.querySelector('app-quote-detail')).toBeNull();
    TestBed.inject(HttpTestingController).expectNone('/api/quotes/1');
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
    const el = await visit('/quotes/new');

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

  it('route_quoteDetailWithTextId_stillShowsTheInvalidLinkPage', async () => {
    configure();
    signIn();
    const el = await visit('/quotes/abc');

    expect(el.querySelector('app-quote-detail [role="alert"]')?.textContent).toContain(
      "That quote link isn't valid.",
    );
    TestBed.inject(HttpTestingController).expectNone(() => true);
  });
});
