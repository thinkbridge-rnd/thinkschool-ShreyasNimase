import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { QuoteFormSignal } from './quote-form-signal';

describe('QuoteFormSignal', () => {
  let fixture: ComponentFixture<QuoteFormSignal>;
  let http: HttpTestingController;
  let createdCount: number;

  async function setup(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteFormSignal);
    createdCount = 0;
    fixture.componentInstance.created.subscribe(() => createdCount++);
    document.body.appendChild(fixture.nativeElement);
    await fixture.whenStable();
  }

  afterEach(() => {
    http.verify();
    (fixture.nativeElement as HTMLElement).remove();
  });

  function el<T extends Element = HTMLElement>(selector: string): T {
    return (fixture.nativeElement as HTMLElement).querySelector(selector) as T;
  }

  const author = () => el<HTMLInputElement>('#sf-quote-author');
  const text = () => el<HTMLTextAreaElement>('#sf-quote-text');
  const button = () => el<HTMLButtonElement>('.quote-form button[type="submit"]');
  const state = (name: 'author' | 'text') => fixture.componentInstance.quoteForm[name]();

  async function type(field: HTMLInputElement | HTMLTextAreaElement, value: string): Promise<void> {
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function blur(field: HTMLElement): Promise<void> {
    field.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    button().click();
    await fixture.whenStable();
  }

  // submit()'s action is a Promise, and whenStable() does not wait for it after a flush.
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  }

  async function submitValid(): Promise<void> {
    await type(author(), 'Ada');
    await type(text(), 'Hello');
    await submit();
  }

  function ariaAttributes(field: HTMLElement): string[] {
    return field
      .getAttributeNames()
      .filter((name) => name.startsWith('aria-'))
      .sort();
  }

  function expectValid(field: HTMLElement): void {
    expect(ariaAttributes(field)).toEqual(['aria-describedby', 'aria-required']);
    expect(field.getAttribute('aria-describedby')).toBe(`${field.id}-count`);
    expect(el(`#${field.id}-error`)).toBeNull();
  }

  function expectInvalid(field: HTMLElement, message: string): void {
    expect(ariaAttributes(field)).toEqual(['aria-describedby', 'aria-invalid', 'aria-required']);
    expect(field.getAttribute('aria-invalid')).toBe('true');
    expect(field.getAttribute('aria-describedby')).toBe(`${field.id}-error ${field.id}-count`);
    expect(el(`#${field.id}-error`).textContent).toContain(message);
  }

  it('render_initial_isPristineUntouchedWithLabelsAndNoErrors', async () => {
    await setup();

    expect(el('label[for="sf-quote-author"]').textContent).toContain('Author');
    expect(el('label[for="sf-quote-text"]').textContent).toContain('Quote text');
    expect(state('author').dirty()).toBe(false);
    expect(state('author').touched()).toBe(false);
    expectValid(author());
    expectValid(text());
    expect(el('.quote-form [role="alert"]')).toBeNull();
  });

  it('type_intoField_marksDirtyButNotTouchedAndHidesError', async () => {
    await setup();

    await type(author(), 'Ada');
    await type(author(), '');

    expect(state('author').dirty()).toBe(true);
    expect(state('author').touched()).toBe(false);
    expect(state('author').invalid()).toBe(true);
    expectValid(author());
  });

  it('blur_emptyField_marksTouchedAndShowsItsErrorOnly', async () => {
    await setup();

    await blur(author());

    expect(state('author').touched()).toBe(true);
    expect(state('author').dirty()).toBe(false);
    expectInvalid(author(), 'Author is required.');
    expectValid(text());
  });

  it.each([
    ['', 'Author is required.'],
    ['   ', 'Author is required.'],
    ['a'.repeat(201), '200 characters or fewer'],
  ])('blur_author%j_showsItsError', async (value, message) => {
    await setup();

    await type(author(), value);
    await blur(author());

    expectInvalid(author(), message);
  });

  it('blur_authorAtLimitWithSurroundingSpaces_isValid', async () => {
    await setup();

    await type(author(), `   ${'a'.repeat(200)}   `);
    await blur(author());

    expect(state('author').valid()).toBe(true);
    expectValid(author());
  });

  it('submit_emptyForm_marksBothTouchedShowsBothErrorsSendsNothingAndFocusesAuthor', async () => {
    await setup();

    await submit();

    expect(state('author').touched()).toBe(true);
    expect(state('text').touched()).toBe(true);
    expectInvalid(author(), 'Author is required.');
    expectInvalid(text(), 'Quote text is required.');
    expect(document.activeElement).toBe(author());
    http.expectNone('/api/quotes');
  });

  it('submit_onlyTextInvalid_focusesText', async () => {
    await setup();
    await type(author(), 'Ada');
    await type(text(), 'a'.repeat(1001));

    await submit();

    expectInvalid(text(), '1000 characters or fewer');
    expectValid(author());
    expect(document.activeElement).toBe(text());
    http.expectNone('/api/quotes');
  });

  it('submit_lengthsAtLimitWithSpaces_sendsTrimmedValues', async () => {
    await setup();
    await type(author(), ` ${'a'.repeat(200)} `);
    await type(text(), ` ${'b'.repeat(1000)} `);

    await submit();

    const req = http.expectOne('/api/quotes');
    expect(req.request.body).toEqual({ author: 'a'.repeat(200), text: 'b'.repeat(1000) });
    req.flush({ id: 1 }, { status: 201, statusText: 'Created' });
    await settle();
  });

  it('counter_typing_announcesOnlyNearOrOverTheLimit', async () => {
    await setup();
    const live = () => el('[aria-live="polite"]').textContent?.trim();

    await type(author(), 'a'.repeat(100));
    expect(el('#sf-quote-author-count').textContent).toContain('100 / 200');
    expect(live()).toBe('');

    await type(author(), 'a'.repeat(180));
    expect(live()).toBe('Author is close to the 200 character limit.');

    await type(author(), 'a'.repeat(201));
    expect(live()).toBe('Author is over the 200 character limit.');
  });

  it('submit_valid_postsResetsToPristineAnnouncesFocusesAndEmits', async () => {
    await setup();

    await submitValid();
    const req = http.expectOne('/api/quotes');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ author: 'Ada', text: 'Hello' });
    req.flush({ id: 7 }, { status: 201, statusText: 'Created' });
    await settle();

    expect(author().value).toBe('');
    expect(text().value).toBe('');
    expect(state('author').dirty()).toBe(false);
    expect(state('author').touched()).toBe(false);
    expectValid(author());
    expectValid(text());
    expect(el('.quote-status').textContent).toContain('Quote #7 added.');
    expect(document.activeElement).toBe(author());
    expect(createdCount).toBe(1);
  });

  it('submit_whileSaving_sendsOnlyOneRequest', async () => {
    await setup();

    await submitValid();
    expect(button().textContent).toContain('Saving…');
    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(author().readOnly).toBe(true);
    await submit();

    http.expectOne('/api/quotes').flush({ id: 1 }, { status: 201, statusText: 'Created' });
    await settle();
    expect(createdCount).toBe(1);
  });

  it('submit_400WithFieldErrors_marksThoseFieldsFocusesFirstHidesServerTextAndClearsOnEdit', async () => {
    await setup();

    await submitValid();
    http
      .expectOne('/api/quotes')
      .flush({ errors: { text: ['RAW SERVER TEXT'] } }, { status: 400, statusText: 'Bad Request' });
    await settle();

    expectInvalid(text(), 'The server did not accept this.');
    expectValid(author());
    expect(document.activeElement).toBe(text());
    expect(el('.quote-form [role="alert"]')).toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('RAW SERVER TEXT');
    expect(text().value).toBe('Hello');

    await type(text(), 'Hello again');

    expect(state('text').errors()).toEqual([]);
    expectValid(text());
  });

  it.each([
    [400, 'add the quote'],
    [401, 'Log in and try again'],
    [403, 'not allowed to add quotes'],
    [500, 'add the quote'],
  ])('submit_status%i_showsFriendlyAlertAndKeepsInput', async (status, message) => {
    await setup();

    await submitValid();
    http
      .expectOne('/api/quotes')
      .flush({ detail: 'RAW SERVER TEXT' }, { status, statusText: 'Error' });
    await settle();

    expect(el('.quote-form [role="alert"]').textContent).toContain(message);
    expect(fixture.nativeElement.textContent).not.toContain('RAW SERVER TEXT');
    expect(author().value).toBe('Ada');
    expect(button().getAttribute('aria-disabled')).toBe('false');
    expect(createdCount).toBe(0);
  });
});
