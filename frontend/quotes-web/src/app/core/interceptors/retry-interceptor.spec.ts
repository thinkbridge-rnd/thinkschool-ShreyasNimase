import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subscription } from 'rxjs';

import { AppError } from '../errors/app-error';
import { errorInterceptor } from './error-interceptor';
import { retryInterceptor } from './retry-interceptor';

const URL = '/api/quotes';

describe('retryInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    // Top of the jitter range: delays are exactly 500, 1000 and 2000 ms.
    vi.spyOn(Math, 'random').mockReturnValue(1);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([errorInterceptor, retryInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  function get(onError: (error: AppError) => void = () => undefined): Subscription {
    return client.get(URL).subscribe({ error: onError });
  }

  function fail(status: number): void {
    http.expectOne(URL).flush(null, { status, statusText: 'Error' });
  }

  function failAndWait(status: number, delay: number): void {
    fail(status);
    vi.advanceTimersByTime(delay - 1);
    http.expectNone(URL);
    vi.advanceTimersByTime(1);
  }

  it.each([0, 502, 503, 504])('get_status%i_retriesThreeTimesWithBackoffThenFails', (status) => {
    let received: AppError | undefined;
    get((error) => (received = error));

    failAndWait(status, 500);
    failAndWait(status, 1000);
    failAndWait(status, 2000);
    expect(received).toBeUndefined();
    fail(status);
    vi.advanceTimersByTime(60_000);

    http.expectNone(URL);
    expect(received?.status).toBe(status);
  });

  it('get_lowestJitter_waitsHalfTheDelay', () => {
    vi.mocked(Math.random).mockReturnValue(0);
    get();

    failAndWait(503, 250);

    http.expectOne(URL).flush([]);
  });

  it('get_succeedsOnRetry_deliversTheResult', () => {
    let result: unknown;
    client.get(URL).subscribe((value) => (result = value));

    failAndWait(503, 500);
    http.expectOne(URL).flush([1]);

    expect(result).toEqual([1]);
  });

  it.each([400, 401, 403, 404, 409, 500])('get_status%i_isNotRetried', (status) => {
    get();

    fail(status);
    vi.advanceTimersByTime(60_000);

    http.expectNone(URL);
  });

  it.each(['POST', 'PUT', 'PATCH', 'DELETE'])('%s_status503_isNotRetried', (method) => {
    client.request(method, URL).subscribe({ error: () => undefined });

    fail(503);
    vi.advanceTimersByTime(60_000);

    http.expectNone(URL);
  });

  it('get_unsubscribedDuringBackoff_sendsNothingMore', () => {
    const subscription = get();
    fail(503);

    subscription.unsubscribe();
    vi.advanceTimersByTime(60_000);

    http.expectNone(URL);
  });
});
