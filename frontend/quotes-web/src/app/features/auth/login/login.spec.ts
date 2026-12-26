import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Login } from './login';

describe('Login', () => {
  let harness: RouterTestingHarness;
  let http: HttpTestingController;

  async function visit(url: string): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'login', component: Login },
          { path: '**', children: [] },
        ]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create(url);
  }

  afterEach(() => http.verify());

  function el<T extends Element = HTMLElement>(selector: string): T {
    return harness.routeNativeElement?.querySelector(selector) as T;
  }

  async function submit(email: string, password: string): Promise<void> {
    for (const [selector, value] of [
      ['#login-email', email],
      ['#login-password', password],
    ]) {
      const input = el<HTMLInputElement>(selector);
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    el<HTMLButtonElement>('.login__submit').click();
    await harness.fixture.whenStable();
  }

  const tokens = { access_token: 'a', refresh_token: 'r', expires_in: 900 };

  it('togglePassword_clicked_showsThenHidesThePassword', async () => {
    await visit('/login');
    const type = () => el<HTMLInputElement>('#login-password').type;

    el<HTMLButtonElement>('.login__toggle').click();
    await harness.fixture.whenStable();
    expect(type()).toBe('text');

    el<HTMLButtonElement>('.login__toggle').click();
    await harness.fixture.whenStable();
    expect(type()).toBe('password');
  });

  it.each([
    ['/login?returnUrl=%2Fquotes%2Fnew', 'Please log in to create a quote.'],
    ['/login?returnUrl=%2Fquotes', ''],
    ['/login', ''],
  ])('render_from%s_showsPrompt "%s"', async (url, expected) => {
    await visit(url);
    await harness.fixture.whenStable();

    expect(el('.login__prompt').getAttribute('role')).toBe('status');
    expect(el('.login__prompt').textContent?.trim()).toBe(expected);
  });

  it('blur_emptyFields_showsNoErrorUntilSubmit', async () => {
    await visit('/login');

    for (const selector of ['#login-email', '#login-password']) {
      el(selector).dispatchEvent(new Event('blur'));
    }
    await harness.fixture.whenStable();

    expect(el('.login__field-error')).toBeNull();
    expect(el('#login-email').getAttribute('aria-invalid')).toBeNull();
  });

  it('submit_empty_showsErrorsAndSendsNothing', async () => {
    await visit('/login');

    await submit('', '');

    expect(el('#login-email').getAttribute('aria-invalid')).toBe('true');
    expect(el('#login-password').getAttribute('aria-invalid')).toBe('true');
    http.expectNone('/api/auth/login');
  });

  it.each([
    ['/login?returnUrl=%2Fsomewhere', '/somewhere'],
    ['/login', '/'],
    ['/login?returnUrl=https%3A%2F%2Fexample.com', '/'],
    ['/login?returnUrl=%2F%2Fexample.com', '/'],
  ])('submit_accepted_from%s_goesTo%s', async (url, expected) => {
    await visit(url);

    await submit('a@b.c', 'pw');
    http.expectOne('/api/auth/login').flush(tokens);
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(expected);
  });

  it('submit_whileSigningIn_saysSoAndSendsOneRequest', async () => {
    await visit('/login');

    await submit('a@b.c', 'pw');
    await submit('a@b.c', 'pw');

    expect(el('.login__submit').textContent).toContain('Signing in...');
    expect(el('.login__submit').getAttribute('aria-disabled')).toBe('true');
    http.expectOne('/api/auth/login').flush(tokens);
  });

  it.each([
    [401, 'email or password is wrong'],
    [0, 'Check your connection'],
  ])('submit_status%i_showsFriendlyAlert', async (status, message) => {
    await visit('/login');

    await submit('a@b.c', 'pw');
    http
      .expectOne('/api/auth/login')
      .flush({ detail: 'RAW SERVER TEXT' }, { status, statusText: 'Error' });
    await harness.fixture.whenStable();

    expect(el('[role="alert"]').textContent).toContain(message);
    expect(harness.routeNativeElement?.textContent).not.toContain('RAW SERVER TEXT');
  });
});
