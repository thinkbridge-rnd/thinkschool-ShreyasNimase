import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Auth } from './auth';
import { fakeToken } from './fake-token';

const pair = (n: number) => ({ access_token: `access-${n}`, expires_in: 900 });
const noContent = { status: 204, statusText: 'No Content' };

describe('Auth', () => {
  let auth: Auth;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(Auth);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    http.verify();
  });

  function signIn(): void {
    auth.signIn('a@b.c', 'pw').subscribe();
    http.expectOne('/api/auth/login').flush(pair(1));
  }

  it('signIn_accepted_storesTheAccessToken', () => {
    signIn();

    expect(auth.isSignedIn()).toBe(true);
    expect(auth.token()).toBe('access-1');
  });

  it('refresh_calledTwiceAtOnce_sendsOneRequestAndUsesTheNewTokenNextTime', () => {
    signIn();
    const received: string[] = [];

    auth.refresh().subscribe((t) => received.push(t));
    auth.refresh().subscribe((t) => received.push(t));
    const req = http.expectOne('/api/auth/refresh');
    expect(req.request.body).toEqual({});
    expect(req.request.headers.get('X-Quotes-Auth')).toBe('1');
    req.flush(pair(2));

    expect(received).toEqual(['access-2', 'access-2']);
    auth.refresh().subscribe();
    http.expectOne('/api/auth/refresh').flush(pair(3));
  });

  it('refresh_rejected_signsOut', () => {
    signIn();
    let failed = false;

    auth.refresh().subscribe({ error: () => (failed = true) });
    http.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(auth.isSignedIn()).toBe(false);
  });

  it('signOut_signedIn_clearsAtOnceAndAsksTheApiToRevoke', () => {
    signIn();

    auth.signOut();

    expect(auth.isSignedIn()).toBe(false);
    const req = http.expectOne('/api/auth/logout');
    expect(req.request.headers.get('X-Quotes-Auth')).toBe('1');
    req.flush(null, noContent);
  });

  it('refresh_answeredAfterSignOut_doesNotSignBackIn', () => {
    signIn();
    auth.refresh().subscribe({ error: () => undefined });
    const refresh = http.expectOne('/api/auth/refresh');

    auth.signOut();
    http.expectOne('/api/auth/logout').flush(null);
    refresh.flush(pair(2));

    expect(auth.isSignedIn()).toBe(false);
  });

  it('email_signedIn_isReadFromTheAccessToken', () => {
    auth.signIn('typed@b.c', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: fakeToken('zoë@quotes.local'), expires_in: 900 });

    expect(auth.email()).toBe('zoë@quotes.local');
  });

  it('restore_cookieAccepted_signsInWithoutTheSignInNotice', () => {
    auth.restore().subscribe();
    auth.restore().subscribe();
    http.expectOne('/api/auth/refresh').flush(pair(1));

    expect(auth.token()).toBe('access-1');
    expect(auth.justSignedIn()).toBe(false);
  });

  it('restore_noCookie_staysSignedOutAndDoesNotAskAgain', () => {
    let done = 0;
    auth.restore().subscribe(() => done++);
    http.expectOne('/api/auth/refresh').flush(null, noContent);

    auth.restore().subscribe(() => done++);

    http.expectNone('/api/auth/refresh');
    expect(done).toBe(2);
    expect(auth.isSignedIn()).toBe(false);
  });

  it('restore_apiUnreachable_asksAgainNextTime', () => {
    auth.restore().subscribe();
    http.expectOne('/api/auth/refresh').flush(null, { status: 502, statusText: 'Bad Gateway' });

    auth.restore().subscribe();
    http.expectOne('/api/auth/refresh').flush(pair(1));

    expect(auth.isSignedIn()).toBe(true);
  });

  it('refresh_thenSignOut_sendsLogoutOnlyAfterTheRefreshIsAnswered', async () => {
    // jsdom has no Web Locks, so queue the callbacks the way an exclusive lock does.
    let queue: Promise<unknown> = Promise.resolve();
    const request = (_name: string, run: () => Promise<void>) =>
      (queue = queue.then(() => run()));
    vi.stubGlobal('navigator', { locks: { request } });
    auth.refresh().subscribe({ error: () => undefined });
    auth.signOut();
    const refresh = await vi.waitFor(() => http.expectOne('/api/auth/refresh'));
    http.expectNone('/api/auth/logout');

    refresh.flush(pair(2));
    const logout = await vi.waitFor(() => http.expectOne('/api/auth/logout'));
    logout.flush(null, noContent);

    expect(auth.isSignedIn()).toBe(false);
  });
});
