import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, map, of, shareReplay, throwError } from 'rxjs';

import { emailFromToken, userIdFromToken } from './token-email';
import { withAuthLock } from './auth-lock';

interface TokenResponse {
  access_token: string;
  expires_in: number;
}

// The API and the proxy expect this exact header on refresh and logout.
const CSRF_HEADERS = { 'X-Quotes-Auth': '1' };

class NoSession extends Error {}

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);

  private readonly accessToken = signal('');
  private readonly signInNotice = signal(false);

  private refreshing?: Observable<string>;
  private restoring?: Observable<void>;

  // Stops a late refresh from reviving a signed-out session.
  private session = 0;

  readonly token = this.accessToken.asReadonly();
  readonly email = computed(() => emailFromToken(this.accessToken()));
  readonly userId = computed(() => userIdFromToken(this.accessToken()));
  readonly justSignedIn = this.signInNotice.asReadonly();
  readonly isSignedIn = computed(() => this.accessToken() !== '');

  signIn(email: string, password: string): Observable<void> {
    // Locked so a refresh still in flight can't overwrite the new cookie.
    return withAuthLock(() =>
      this.http.post<TokenResponse>('/api/auth/login', { email, password }),
    ).pipe(
      map((response) => {
        this.clear();
        this.accessToken.set(response.access_token);
        this.signInNotice.set(true);
      }),
    );
  }

  // Picks up the session left in the refresh cookie, for example after a reload.
  restore(): Observable<void> {
    this.restoring ??= this.refresh().pipe(
      map(() => undefined),
      catchError((error: unknown) => {
        // Only "no cookie" is final; after any other failure the next caller asks again.
        if (!(error instanceof NoSession)) {
          this.restoring = undefined;
        }
        return of(undefined);
      }),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.restoring;
  }

  // A refresh token works once (reuse revokes the chain), so callers share one request.
  refresh(): Observable<string> {
    if (this.refreshing) {
      return this.refreshing;
    }
    const session = this.session;
    this.refreshing = withAuthLock(() =>
      this.http.post<TokenResponse | null>('/api/auth/refresh', {}, { headers: CSRF_HEADERS }),
    ).pipe(
      map((response) => {
        if (session !== this.session) {
          throw new Error('Signed out during refresh');
        }
        // 204: there is no refresh cookie.
        if (!response) {
          throw new NoSession('Not signed in');
        }
        this.accessToken.set(response.access_token);
        return response.access_token;
      }),
      catchError((error: unknown) => {
        if (session === this.session) {
          this.clear();
        }
        return throwError(() => error);
      }),
      finalize(() => {
        if (session === this.session) {
          this.refreshing = undefined;
        }
      }),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.refreshing;
  }

  signOut(): void {
    this.clear();
    withAuthLock(() =>
      this.http.post('/api/auth/logout', {}, { headers: CSRF_HEADERS }),
    ).subscribe({ error: () => undefined });
  }

  dismissSignInNotice(): void {
    this.signInNotice.set(false);
  }

  private clear(): void {
    this.session++;
    this.refreshing = undefined;
    this.accessToken.set('');
    this.signInNotice.set(false);
  }
}
