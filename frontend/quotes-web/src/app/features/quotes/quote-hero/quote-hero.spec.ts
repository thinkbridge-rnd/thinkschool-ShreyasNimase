import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { QuoteHero } from './quote-hero';

describe('QuoteHero', () => {
  it('render_hero_linksToTheNewQuotePageAndHidesTheArtFromScreenReaders', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(QuoteHero);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const add = el.querySelector('a.hero__add');
    expect(add?.getAttribute('href')).toBe('/quotes/new');
    expect(add?.textContent?.trim()).toBe('Add Your Quote');
    expect(el.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });
});
