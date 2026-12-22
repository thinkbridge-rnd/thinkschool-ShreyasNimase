import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { App } from './app';
import { routes } from './app.routes';

describe('App', () => {
  async function visit(url: string): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('route_quotes_showsTheQuoteListWithoutSigningIn', async () => {
    const el = await visit('/quotes');

    expect(el.querySelector('app-quote-list')).not.toBeNull();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/quotes');
  });

  it('route_login_showsTheLoginPage', async () => {
    const el = await visit('/login');

    expect(el.querySelector('app-login')).not.toBeNull();
  });
});
