import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Auth } from '../auth/auth';
import { authInterceptor } from './auth-interceptor';

const unauthorized = { status: 401, statusText: 'Unauthorized' };

describe('authInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function pair(n: number) {
    return { access_token: `access-${n}`, refresh_token: `refresh-${n}`, expires_in: 900 };
  }

  function signIn(): void {
    TestBed.inject(Auth).signIn('a@b.c', 'pw').subscribe();
    http.expectOne('/api/auth/login').flush(pair(1));
  }

  function header(url: string): string | null {
    const req = http.expectOne(url);
    req.flush(null);
    return req.request.headers.get('Authorization');
  }

  it('intercept_signedIn_addsBearerHeaderToOurApiOnly', () => {
    signIn();

    client.get('/api/quotes').subscribe();
    expect(header('/api/quotes')).toBe('Bearer access-1');

    client.get('https://example.com/api/quotes').subscribe();
    expect(header('https://example.com/api/quotes')).toBeNull();

    client.get('//example.com/api/quotes').subscribe();
    expect(header('//example.com/api/quotes')).toBeNull();
  });

  it('intercept_signedIn_sendsTheTokenInXUserTokenToQuotesCallsOnly', () => {
    signIn();
    const sent = (url: string) => {
      client.get(url).subscribe();
      const req = http.expectOne(url);
      req.flush(null);
      return req.request.headers.get('X-User-Token');
    };

    expect(sent('/api/quotes')).toBe('access-1');
    expect(sent('/api/auth/logout')).toBeNull();
    expect(sent('https://example.com/api/quotes')).toBeNull();
    expect(sent('//example.com/api/quotes')).toBeNull();
  });

  it('intercept_signedOut_addsNoHeader', () => {
    client.get('/api/quotes').subscribe();

    const req = http.expectOne('/api/quotes');
    req.flush(null);
    expect(req.request.headers.keys()).toEqual([]);
  });

  it('intercept_twoRequestsGet401_refreshOnceAndRetryBoth', () => {
    signIn();
    client.post('/api/quotes', 1).subscribe();
    client.post('/api/quotes', 2).subscribe();
    const [first, second] = http.match('/api/quotes');

    first.flush(null, unauthorized);
    second.flush(null, unauthorized);
    http.expectOne('/api/auth/refresh').flush(pair(2));

    const retries = http.match('/api/quotes');
    expect(retries.map((r) => r.request.headers.get('Authorization'))).toEqual([
      'Bearer access-2',
      'Bearer access-2',
    ]);
    expect(retries.map((r) => r.request.headers.get('X-User-Token'))).toEqual([
      'access-2',
      'access-2',
    ]);
    retries.forEach((r) => r.flush(null));
  });

  it('intercept_refreshFails_passesOnTheOriginal401AndSignsOut', () => {
    signIn();
    let status = 0;
    client.post('/api/quotes', 1).subscribe({ error: (e) => (status = e.status) });

    http.expectOne('/api/quotes').flush(null, unauthorized);
    http.expectOne('/api/auth/refresh').flush(null, { status: 500, statusText: 'Error' });

    expect(status).toBe(401);
    expect(TestBed.inject(Auth).isSignedIn()).toBe(false);
  });

  it('intercept_retryAlsoGets401_doesNotRefreshAgain', () => {
    signIn();
    let status = 0;
    client.post('/api/quotes', 1).subscribe({ error: (e) => (status = e.status) });

    http.expectOne('/api/quotes').flush(null, unauthorized);
    http.expectOne('/api/auth/refresh').flush(pair(2));
    http.expectOne('/api/quotes').flush(null, unauthorized);

    expect(status).toBe(401);
    http.expectNone('/api/auth/refresh');
  });
});
