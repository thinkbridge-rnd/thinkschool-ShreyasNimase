import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { retry, throwError, timer } from 'rxjs';

const MAX_RETRIES = 3;
const BASE_DELAY_MS = 500;
const RETRYABLE_STATUSES = new Set([0, 502, 503, 504]);

// Between half and all of 500, 1000, 2000 ms, so clients don't retry in step.
function backoff(attempt: number): number {
  const ceiling = BASE_DELAY_MS * 2 ** (attempt - 1);
  return ceiling / 2 + (Math.random() * ceiling) / 2;
}

// GET only: repeating a write could apply it twice.
export const retryInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.method !== 'GET') {
    return next(req);
  }
  return next(req).pipe(
    retry({
      count: MAX_RETRIES,
      delay: (error: unknown, attempt) =>
        error instanceof HttpErrorResponse && RETRYABLE_STATUSES.has(error.status)
          ? timer(backoff(attempt))
          : throwError(() => error),
    }),
  );
};
