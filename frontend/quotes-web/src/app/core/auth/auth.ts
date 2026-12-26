import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, map, shareReplay, throwError } from 'rxjs';

interface TokenResponse {
  access_token: string;
  refresh_token: string;
  expires_in: number;
}

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);

  private readonly accessToken = signal('');
  private refreshToken = '';
  private readonly signedInEmail = signal('');
  private readonly signInNotice = signal(false);

  private refreshing?: Observable<string>;

  // Stops a late refresh from reviving a signed-out session.
  private session = 0;

  readonly token = this.accessToken.asReadonly();
  readonly email = this.signedInEmail.asReadonly();
  readonly justSignedIn = this.signInNotice.asReadonly();
  readonly isSignedIn = computed(() => this.accessToken() !== '');

  signIn(email: string, password: string): Observable<void> {
    return this.http.post<TokenResponse>('/api/auth/login', { email, password }).pipe(
      map((response) => {
        this.clear();
        this.store(response);
        this.signedInEmail.set(email);
        this.signInNotice.set(true);
      }),
    );
  }

  // A refresh token works once (reuse revokes the chain), so callers share one request.
  refresh(): Observable<string> {
    if (this.refreshing) {
      return this.refreshing;
    }
    if (this.refreshToken === '') {
      return throwError(() => new Error('Not signed in'));
    }
    const session = this.session;
    this.refreshing = this.http
      .post<TokenResponse>('/api/auth/refresh', { refresh_token: this.refreshToken })
      .pipe(
        map((response) => {
          if (session !== this.session) {
            throw new Error('Signed out during refresh');
          }
          this.store(response);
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
    const token = this.refreshToken;
    this.clear();
    if (token !== '') {
      this.http
        .post('/api/auth/logout', { refresh_token: token })
        .subscribe({ error: () => undefined });
    }
  }

  dismissSignInNotice(): void {
    this.signInNotice.set(false);
  }

  private store(response: TokenResponse): void {
    this.accessToken.set(response.access_token);
    this.refreshToken = response.refresh_token;
  }

  private clear(): void {
    this.session++;
    this.refreshing = undefined;
    this.refreshToken = '';
    this.accessToken.set('');
    this.signedInEmail.set('');
    this.signInNotice.set(false);
  }
}
