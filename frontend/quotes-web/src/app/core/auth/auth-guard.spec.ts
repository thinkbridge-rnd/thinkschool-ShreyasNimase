import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { Observable, firstValueFrom } from 'rxjs';

import { Auth } from './auth';
import { authGuard } from './auth-guard';

describe('authGuard', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function runGuard(url: string) {
    return TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot),
    );
  }

  it('authGuard_signedIn_allowsNavigation', () => {
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: 'a', expires_in: 900 });

    expect(runGuard('/quotes/new')).toBe(true);
  });

  it('authGuard_sessionRestored_allowsNavigation', async () => {
    const result = firstValueFrom(runGuard('/quotes/new') as Observable<boolean | UrlTree>);
    http.expectOne('/api/auth/refresh').flush({ access_token: 'a', expires_in: 900 });

    expect(await result).toBe(true);
  });

  it('authGuard_noSession_redirectsToLoginWithReturnUrl', async () => {
    const pending = firstValueFrom(runGuard('/quotes/new') as Observable<boolean | UrlTree>);
    http.expectOne('/api/auth/refresh').flush(null, { status: 204, statusText: 'No Content' });
    const result = await pending;

    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe(
      '/login?returnUrl=%2Fquotes%2Fnew',
    );
  });
});
