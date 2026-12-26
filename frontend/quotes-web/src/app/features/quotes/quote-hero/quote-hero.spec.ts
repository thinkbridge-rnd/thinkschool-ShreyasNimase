import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { QuoteHero } from './quote-hero';

describe('QuoteHero', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    return TestBed.createComponent(QuoteHero);
  }

  it('render_hero_showsAddButtonAndHidesTheArtFromScreenReaders', async () => {
    const fixture = setup();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const add = el.querySelector('button.hero__add');
    expect(add?.textContent?.trim()).toBe('Add Your Quote');
    expect(el.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('addQuote_signedOut_emitsSignInRequiredAndDoesNotNavigate', () => {
    const fixture = setup();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    const emitted = vi.fn();
    fixture.componentInstance.signInRequired.subscribe(emitted);

    (fixture.nativeElement.querySelector('button.hero__add') as HTMLButtonElement).click();

    expect(emitted).toHaveBeenCalledTimes(1);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('addQuote_signedIn_navigatesToNewQuote', () => {
    const fixture = setup();
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: 'access', refresh_token: 'refresh', expires_in: 900 });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const emitted = vi.fn();
    fixture.componentInstance.signInRequired.subscribe(emitted);

    (fixture.nativeElement.querySelector('button.hero__add') as HTMLButtonElement).click();

    expect(navigate).toHaveBeenCalledWith('/quotes/new');
    expect(emitted).not.toHaveBeenCalled();
    http.verify();
  });
});
