import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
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

    expect(el().querySelector('h1')?.textContent?.trim()).toBe('Add a quote');
    const back = el().querySelector('a.new__back');
    expect(back?.textContent).toContain('Back to quotes');
    expect(back?.getAttribute('href')).toBe('/');
    expect(el().querySelector('app-quote-form')).not.toBeNull();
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

  it('quoteForm_created_reloadsPageOneOfTheList', async () => {
    await setup();
    const store = TestBed.inject(QuotesStore);

    fixture.debugElement.query(By.directive(QuoteForm)).componentInstance.created.emit();

    expect(store.status()).toBe('loading');
    http
      .expectOne((r) => r.url === '/api/quotes' && r.params.get('page') === '1')
      .flush([]);
  });
});
