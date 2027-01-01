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

  it('render_hero_showsBothButtonsAndHidesTheArtFromScreenReaders', async () => {
    const fixture = setup();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const add = el.querySelector('button.hero__add');
    expect(add?.textContent?.trim()).toBe('Add Your Quote');
    expect(el.querySelector('button.hero__collections')?.textContent?.trim()).toBe(
      'Your Collections',
    );
    expect(el.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it.each([
    ['hero__add', 'Log in required to add a quote.'],
    ['hero__collections', 'Log in required to see your collections.'],
  ])('%s_signedOut_emitsItsMessageAndDoesNotNavigate', (button, message) => {
    const fixture = setup();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    const emitted = vi.fn();
    fixture.componentInstance.signInRequired.subscribe(emitted);

    (fixture.nativeElement.querySelector(`.${button}`) as HTMLButtonElement).click();

    expect(emitted).toHaveBeenCalledExactlyOnceWith(message);
    expect(navigate).not.toHaveBeenCalled();
  });

  it.each([
    ['hero__add', '/quotes/new'],
    ['hero__collections', '/collections'],
  ])('%s_signedIn_opensItsPage', (button, url) => {
    const fixture = setup();
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: 'access', expires_in: 900 });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const emitted = vi.fn();
    fixture.componentInstance.signInRequired.subscribe(emitted);

    (fixture.nativeElement.querySelector(`.${button}`) as HTMLButtonElement).click();

    expect(navigate).toHaveBeenCalledWith(url);
    expect(emitted).not.toHaveBeenCalled();
    http.verify();
  });
});
