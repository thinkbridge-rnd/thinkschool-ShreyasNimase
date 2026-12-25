import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Quote } from '../data/quote.model';
import { QuotesStore } from '../data/quotes-store';
import { QuoteForm } from '../quote-form/quote-form';
import { QuoteNew } from './quote-new';

describe('QuoteNew', () => {
  let fixture: ComponentFixture<QuoteNew>;
  let http: HttpTestingController;

  async function setup(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteNew);
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => http.verify());

  it('render_page_showsHeadingBackLinkAndTheForm', async () => {
    await setup();

    expect(el().querySelector('h1')?.textContent?.trim()).toBe('Create quote');
    const back = el().querySelector('a.new__back');
    expect(back?.textContent).toContain('Back to Quotes');
    expect(back?.getAttribute('href')).toBe('/');
    expect(el().querySelector('app-header .new__back')).toBeNull();
    expect(el().querySelector('.new__subtitle')?.textContent?.trim()).toBe(
      'Share a timeless quote or idea with the community',
    );
    expect(el().querySelector('.new__card app-quote-form')).not.toBeNull();
  });

  it('header_signedIn_showsOnlyTheAvatarWhoseMenuHasLogout', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: 'a', refresh_token: 'r', expires_in: 900 });
    fixture = TestBed.createComponent(QuoteNew);
    await fixture.whenStable();
    const header = el().querySelector('app-header') as HTMLElement;

    const avatar = header.querySelector('button.app-header__avatar') as HTMLButtonElement;
    expect(avatar.textContent?.trim()).toBe('A');
    expect(header.querySelector('a[href="/quotes/new"]')).toBeNull();
    expect(header.textContent).not.toContain('Authenticated Session');
    expect(header.querySelector('.app-header__logout')).toBeNull();

    avatar.click();
    await fixture.whenStable();

    expect(avatar.getAttribute('aria-expanded')).toBe('true');
    expect(header.querySelector('.app-header__logout')?.textContent?.trim()).toBe('Logout');
  });

  it('render_page_focusesTheHeading', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteNew);
    document.body.appendChild(el());
    await fixture.whenStable();

    expect(document.activeElement).toBe(el().querySelector('h1'));
    el().remove();
  });

  it('quoteForm_created_marksListStaleSetsNoticeAndNavigatesHome', async () => {
    await setup();
    const store = TestBed.inject(QuotesStore);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    store.ensureLoaded();
    http.expectOne((r) => r.url === '/api/quotes').flush([]);
    expect(store.status()).toBe('success');
    const saved: Quote = { id: 12, author: 'Ada', text: 'Hello', createdAtUtc: '2026-01-01T00:00:00Z' };

    fixture.debugElement.query(By.directive(QuoteForm)).componentInstance.created.emit(saved);

    expect(store.status()).toBe('idle');
    http.expectNone((r) => r.url === '/api/quotes');
    expect(store.takeNotice()).toBe('Quote added successfully');
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/'], { replaceUrl: true });
  });
});
