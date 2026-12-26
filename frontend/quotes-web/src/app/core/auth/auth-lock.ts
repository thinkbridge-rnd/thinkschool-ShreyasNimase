import { Observable } from 'rxjs';

// One auth call at a time across tabs: a refresh token sent twice revokes the session.
export function withAuthLock<T>(request: () => Observable<T>): Observable<T> {
  if (!navigator.locks) {
    return request();
  }
  return new Observable<T>((subscriber) => {
    navigator.locks
      .request(
        'quotes-auth',
        () =>
          // Held until the response arrives, even if the caller stops listening, so the cookie is updated.
          new Promise<void>((release) => {
            request().subscribe({
              next: (value) => subscriber.next(value),
              error: (error: unknown) => {
                subscriber.error(error);
                release();
              },
              complete: () => {
                subscriber.complete();
                release();
              },
            });
          }),
      )
      .catch((error: unknown) => subscriber.error(error));
  });
}
