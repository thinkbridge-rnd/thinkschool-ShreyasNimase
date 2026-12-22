import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Auth } from './auth';

const pair = (n: number) => ({
  access_token: `access-${n}`,
  refresh_token: `refresh-${n}`,
  expires_in: 900,
});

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

  afterEach(() => http.verify());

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
    expect(req.request.body).toEqual({ refresh_token: 'refresh-1' });
    req.flush(pair(2));

    expect(received).toEqual(['access-2', 'access-2']);
    auth.refresh().subscribe();
    expect(http.expectOne('/api/auth/refresh').request.body).toEqual({
      refresh_token: 'refresh-2',
    });
  });

  it('refresh_rejected_signsOut', () => {
    signIn();
    let failed = false;

    auth.refresh().subscribe({ error: () => (failed = true) });
    http.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(auth.isSignedIn()).toBe(false);
  });

  it('signOut_signedIn_clearsAtOnceAndRevokesTheRefreshToken', () => {
    signIn();

    auth.signOut();

    expect(auth.isSignedIn()).toBe(false);
    const req = http.expectOne('/api/auth/logout');
    expect(req.request.body).toEqual({ refresh_token: 'refresh-1' });
    req.flush(null, { status: 204, statusText: 'No Content' });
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
});
