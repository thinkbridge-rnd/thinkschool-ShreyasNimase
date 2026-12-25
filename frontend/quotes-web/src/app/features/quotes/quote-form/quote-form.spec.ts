import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { Quote } from '../data/quote.model';
import { QuoteForm } from './quote-form';

describe('QuoteForm', () => {
  let fixture: ComponentFixture<QuoteForm>;
  let http: HttpTestingController;
  let createdCount: number;

  async function setup(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(QuoteForm);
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

  const author = () => el<HTMLInputElement>('#quote-author');
  const text = () => el<HTMLTextAreaElement>('#quote-text');
  const button = () => el<HTMLButtonElement>('.quote-form button[type="submit"]');

  async function type(field: HTMLInputElement | HTMLTextAreaElement, value: string): Promise<void> {
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    button().click();
    await fixture.whenStable();
  }

  async function submitValid(): Promise<void> {
    await type(author(), 'Ada');
    await type(text(), 'Hello');
    await submit();
  }

  function expectValid(field: HTMLElement): void {
    expect(field.getAttribute('aria-invalid')).toBeNull();
    expect(field.getAttribute('aria-describedby')).toBe(`${field.id}-count`);
  }

  function expectInvalid(field: HTMLElement, message: string): void {
    expect(field.getAttribute('aria-invalid')).toBe('true');
    expect(field.getAttribute('aria-describedby')).toBe(`${field.id}-error ${field.id}-count`);
    expect(el(`#${field.id}-error`).textContent).toContain(message);
  }

  it('render_initial_hasLabelsAndNoErrors', async () => {
    await setup();

    expect(el('label[for="quote-author"]').textContent).toContain('Author');
    expect(el('label[for="quote-text"]').textContent).toContain('Quote text');
    expectValid(author());
    expectValid(text());
    expect(el('.quote-form [role="alert"]')).toBeNull();
  });

  it('render_initial_showsPlaceholdersAHiddenHeadingAndACancelLinkHome', async () => {
    await setup();

    expect(author().placeholder).toBe('e.g., Albert Einstein');
    expect(text().placeholder).toBe('Type the quote text here...');
    const heading = el('#quote-form-heading');
    expect(heading.textContent?.trim()).toBe('New quote');
    expect(heading.classList).toContain('visually-hidden');
    const cancel = el<HTMLAnchorElement>('.quote-form a.cancel');
    expect(cancel.textContent?.trim()).toBe('Cancel');
    expect(cancel.getAttribute('href')).toBe('/');
  });

  it.each([
    ['#quote-author-count', '0 / 200'],
    ['#quote-text-count', '0 / 1000'],
  ])('counter_%s_showsTheShortTextAndKeepsCharactersForScreenReaders', async (id, shown) => {
    await setup();

    const count = el(id);
    const hidden = count.querySelector('.visually-hidden');
    expect(hidden?.textContent?.trim()).toBe('characters');
    expect(count.textContent?.replace(hidden?.textContent ?? '', '').trim()).toBe(shown);
    expect(count.textContent?.replace(/\s+/g, ' ').trim()).toBe(`${shown} characters`);
  });

  it('submitButton_idleAndSaving_hidesThePlusFromScreenReadersAndDropsItWhileSaving', async () => {
    await setup();
    const plus = button().querySelector('[aria-hidden="true"]');
    const idleName = button().textContent?.replace(plus?.textContent ?? '', '').trim();

    await submitValid();
    const savingText = button().textContent?.trim();
    const savingPlus = button().querySelector('[aria-hidden="true"]');
    http.expectOne('/api/quotes').flush({ id: 1, author: 'Ada', text: 'Hello', createdAtUtc: '2026-01-01T00:00:00Z' });
    await fixture.whenStable();

    expect(plus?.textContent?.trim()).toBe('+');
    expect(idleName).toBe('Add quote');
    expect(savingText).toBe('Saving…');
    expect(savingPlus).toBeNull();
  });

  it('blur_emptyField_showsItsErrorOnly', async () => {
    await setup();

    author().dispatchEvent(new Event('blur'));
    await fixture.whenStable();

    expectInvalid(author(), 'Author is required.');
    expectValid(text());
  });

  it('submit_emptyForm_showsBothErrorsSendsNothingAndFocusesAuthor', async () => {
    await setup();

    await submit();

    expectInvalid(author(), 'Author is required.');
    expectInvalid(text(), 'Quote text is required.');
    expect(document.activeElement).toBe(author());
    http.expectNone('/api/quotes');
  });

  it('submit_whitespaceAuthor_isRequired', async () => {
    await setup();
    await type(author(), '   ');
    await type(text(), 'Hello');

    await submit();

    expectInvalid(author(), 'Author is required.');
    expectValid(text());
    http.expectNone('/api/quotes');
  });

  it('submit_authorTooLong_showsLimitError', async () => {
    await setup();
    await type(author(), 'a'.repeat(201));
    await type(text(), 'Hello');

    await submit();

    expectInvalid(author(), '200 characters or fewer');
    expectValid(text());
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
  });

  it('counter_typing_announcesOnlyNearOrOverTheLimit', async () => {
    await setup();
    const live = () => el('[aria-live="polite"]').textContent?.trim();

    await type(author(), 'a'.repeat(100));
    expect(el('#quote-author-count').textContent).toContain('100 / 200');
    expect(live()).toBe('');

    await type(author(), 'a'.repeat(180));
    expect(live()).toBe('Author is close to the 200 character limit.');

    await type(author(), 'a'.repeat(201));
    expect(live()).toBe('Author is over the 200 character limit.');
  });

  it('submit_valid_postsResetsAndEmitsTheSavedQuote', async () => {
    await setup();
    const saved: Quote = { id: 7, author: 'Ada', text: 'Hello', createdAtUtc: '2026-01-01T00:00:00Z' };
    const emitted: Quote[] = [];
    fixture.componentInstance.created.subscribe((quote) => emitted.push(quote));

    await submitValid();
    const req = http.expectOne('/api/quotes');
    expect(req.request.method).toBe('POST');
    req.flush(saved, { status: 201, statusText: 'Created' });
    await fixture.whenStable();

    expect(author().value).toBe('');
    expect(text().value).toBe('');
    expectValid(author());
    expectValid(text());
    expect(el('.quote-status').textContent?.trim()).toBe('');
    expect(createdCount).toBe(1);
    expect(emitted).toEqual([saved]);
  });

  it('submit_whileSaving_sendsOnlyOneRequest', async () => {
    await setup();

    await submitValid();
    expect(button().textContent).toContain('Saving…');
    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(author().readOnly).toBe(true);
    await submit();

    http.expectOne('/api/quotes').flush({ id: 1 }, { status: 201, statusText: 'Created' });
  });

  it('submit_400WithFieldErrors_marksThoseFieldsFocusesFirstAndHidesServerText', async () => {
    await setup();

    await submitValid();
    http
      .expectOne('/api/quotes')
      .flush({ errors: { text: ['RAW SERVER TEXT'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expectInvalid(text(), 'The server did not accept this.');
    expectValid(author());
    expect(document.activeElement).toBe(text());
    expect(el('.quote-form [role="alert"]')).toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('RAW SERVER TEXT');
    expect(text().value).toBe('Hello');

    await type(text(), 'Hello again');
    expectValid(text());
  });

  it.each([
    [400, "weren't accepted"],
    [401, 'Log in and try again'],
    [403, 'not allowed to do that'],
    [500, 'went wrong on our side'],
  ])('submit_status%i_showsFriendlyAlertAndKeepsInput', async (status, message) => {
    await setup();

    await submitValid();
    http
      .expectOne('/api/quotes')
      .flush({ detail: 'RAW SERVER TEXT' }, { status, statusText: 'Error' });
    await fixture.whenStable();

    expect(el('.quote-form [role="alert"]').textContent).toContain(message);
    expect(fixture.nativeElement.textContent).not.toContain('RAW SERVER TEXT');
    expect(author().value).toBe('Ada');
    expect(button().getAttribute('aria-disabled')).toBe('false');
    expect(createdCount).toBe(0);
  });
});
