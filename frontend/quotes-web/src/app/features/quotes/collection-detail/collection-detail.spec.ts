import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { CollectionDetails } from '../data/collection.model';
import { QuotesStore } from '../data/quotes-store';
import { CollectionDetail } from './collection-detail';

const collection: CollectionDetails = {
  id: 3,
  name: 'Favourites',
  quotes: [
    { id: 7, author: 'Ada', text: 'First', createdAtUtc: '2026-01-01T00:00:00Z' },
    { id: 8, author: 'Alan', text: 'Second', createdAtUtc: '2026-01-01T00:00:00Z' },
  ],
};

describe('CollectionDetail', () => {
  let fixture: ComponentFixture<CollectionDetail>;
  let http: HttpTestingController;

  async function open(id: string): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CollectionDetail);
    fixture.componentRef.setInput('collectionId', id);
    await fixture.whenStable();
  }

  async function openLoaded(): Promise<void> {
    await open('3');
    http.expectOne('/api/collections/3').flush(collection);
    await fixture.whenStable();
  }

  function el(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function alertEl(): HTMLElement | null {
    return el().querySelector('[role="alert"]');
  }

  function removeButtons(): HTMLButtonElement[] {
    return [...el().querySelectorAll<HTMLButtonElement>('.collection__remove')];
  }

  function texts(): (string | undefined)[] {
    return [...el().querySelectorAll('.collection__text')].map((t) => t.textContent?.trim());
  }

  function toastText(): string {
    return el().querySelector('.toast__message')?.textContent?.trim() ?? '';
  }

  afterEach(() => http.verify());

  it.each([['abc'], ['0'], ['1.5']])(
    'render_invalidId_showsAFriendlyMessageAndSendsNothing (%s)',
    async (raw) => {
      await open(raw);

      expect(alertEl()?.textContent).toContain("That collection link isn't valid.");
      expect(alertEl()?.querySelector('button')).toBeNull();
      http.expectNone(() => true);
    },
  );

  it('render_loaded_showsNameQuotesAndTitle', async () => {
    await openLoaded();

    expect(el().querySelector('h1')?.textContent).toBe('Favourites');
    expect(TestBed.inject(Title).getTitle()).toBe('Favourites');
    expect(texts()).toEqual(['First', 'Second']);
    expect(el().querySelector('.collection__quote')?.getAttribute('href')).toBe('/quotes/7');
    expect(removeButtons()[0].textContent?.trim()).toBe('Remove quote by Ada');
  });

  it('render_emptyCollection_saysHowToFillIt', async () => {
    await open('3');
    http.expectOne('/api/collections/3').flush({ ...collection, quotes: [] });
    await fixture.whenStable();

    expect(el().querySelector('.collection__empty')?.textContent).toContain('Add to collection');
  });

  it.each([
    [403, "You can't use this collection.", false],
    [404, "couldn't find that", false],
    [500, 'Something went wrong on our side.', true],
  ])('render_apiReturns%i_showsTheMessage', async (status, message, canRetry) => {
    await open('3');
    http.expectOne('/api/collections/3').flush('raw server text', { status, statusText: 'Error' });
    await fixture.whenStable();

    expect(alertEl()?.textContent).toContain(message);
    expect(alertEl()?.querySelector('button') !== null).toBe(canRetry);
    expect(el().textContent).not.toContain('raw server text');
  });

  it('retry_afterAnError_loadsAgain', async () => {
    await open('3');
    http.expectOne('/api/collections/3').flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();

    alertEl()?.querySelector('button')?.click();
    await fixture.whenStable();
    http.expectOne('/api/collections/3').flush(collection);
    await fixture.whenStable();

    expect(alertEl()).toBeNull();
    expect(texts()).toEqual(['First', 'Second']);
  });

  it('open_anotherIdWhilePending_showsOnlyTheNewOne', async () => {
    await open('3');
    const first = http.expectOne('/api/collections/3');

    fixture.componentRef.setInput('collectionId', '4');
    await fixture.whenStable();

    expect(first.cancelled).toBe(true);
    http.expectOne('/api/collections/4').flush({ ...collection, id: 4, name: 'Later' });
    await fixture.whenStable();
    expect(el().querySelector('h1')?.textContent).toBe('Later');
  });

  describe('delete', () => {
    beforeEach(() => {
      // jsdom has no showModal.
      HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
        this.open = true;
      };
    });

    afterEach(() => Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal'));

    function dialog(): HTMLDialogElement | null {
      return el().querySelector('dialog');
    }

    async function click(selector: string): Promise<void> {
      el().querySelector<HTMLButtonElement>(selector)?.click();
      await fixture.whenStable();
    }

    it('askDelete_thenCancelled_sendsNothingAndReturnsFocus', async () => {
      await openLoaded();
      document.body.appendChild(el());
      const icon = el().querySelector('.collection__delete');

      await click('.collection__delete');
      expect(dialog()?.open).toBe(true);
      expect(dialog()?.textContent).toContain('Delete “Favourites”?');
      expect(dialog()?.textContent).toContain('The quotes in it are not deleted.');
      expect(dialog()?.querySelector('button')?.textContent?.trim()).toBe('Cancel');
      await click('.collection__confirm-cancel');
      const focused = document.activeElement;
      el().remove();

      expect(dialog()).toBeNull();
      expect(focused).toBe(icon);
      expect(icon?.getAttribute('aria-label')).toBe('Delete collection');
    });

    it.each([
      [204, 'No Content'],
      [404, 'Not Found'],
    ])('confirmDelete_apiReturns%i_goesToTheListWithAToast', async (status, statusText) => {
      await openLoaded();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      await click('.collection__delete');
      await click('.collection__confirm-delete');
      await click('.collection__confirm-delete');
      const req = http.expectOne('/api/collections/3');
      expect(req.request.method).toBe('DELETE');
      req.flush(null, { status, statusText });

      expect(navigate).toHaveBeenCalledExactlyOnceWith(['/collections']);
      expect(TestBed.inject(QuotesStore).takeNotice()).toBe('Collection deleted.');
    });

    it('confirmDelete_fails_showsTheErrorInTheDialogAndCanTryAgain', async () => {
      await openLoaded();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      await click('.collection__delete');
      await click('.collection__confirm-delete');
      http
        .expectOne('/api/collections/3')
        .flush('raw server text', { status: 500, statusText: 'Error' });
      await fixture.whenStable();

      expect(dialog()?.querySelector('[role="alert"]')?.textContent).toContain(
        'Something went wrong on our side.',
      );
      expect(navigate).not.toHaveBeenCalled();

      await click('.collection__confirm-delete');
      expect(dialog()?.querySelector('[role="alert"]')).toBeNull();
      http.expectOne('/api/collections/3').flush(null);
      expect(navigate).toHaveBeenCalledOnce();
    });

    it('confirmDelete_anotherCollectionOpened_staysThere', async () => {
      await openLoaded();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      await click('.collection__delete');
      await click('.collection__confirm-delete');
      const pending = http.expectOne('/api/collections/3');

      fixture.componentRef.setInput('collectionId', '4');
      await fixture.whenStable();
      http.expectOne('/api/collections/4').flush({ ...collection, id: 4, name: 'Later' });
      await fixture.whenStable();
      pending.flush(null);
      await fixture.whenStable();

      expect(dialog()).toBeNull();
      expect(navigate).not.toHaveBeenCalled();
    });
  });

  it('remove_accepted_dropsTheQuoteShowsAToastAndMovesFocus', async () => {
    await openLoaded();
    document.body.appendChild(el());

    removeButtons()[0].click();
    http.expectOne('/api/collections/3/items/7').flush(null);
    await fixture.whenStable();
    const afterFirst = document.activeElement;
    expect(texts()).toEqual(['Second']);
    expect(toastText()).toBe('Quote removed.');
    expect(afterFirst).toBe(removeButtons()[0]);

    removeButtons()[0].click();
    http.expectOne('/api/collections/3/items/8').flush(null);
    await fixture.whenStable();
    const afterLast = document.activeElement;
    el().remove();

    expect(el().querySelector('.collection__empty')).not.toBeNull();
    expect(afterLast).toBe(el().querySelector('h1'));
  });

  it('remove_alreadyGone_dropsTheQuoteWithANotice', async () => {
    await openLoaded();

    removeButtons()[0].click();
    http
      .expectOne('/api/collections/3/items/7')
      .flush(null, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(texts()).toEqual(['Second']);
    expect(toastText()).toBe('That quote was already removed.');
    expect(el().querySelector('.toast--notice')).not.toBeNull();
    expect(alertEl()).toBeNull();
  });

  it('remove_changedElsewhere_keepsTheQuoteAndLetsTheUserTryAgain', async () => {
    await openLoaded();

    removeButtons()[0].click();
    removeButtons()[1].click();
    http
      .expectOne('/api/collections/3/items/7')
      .flush(null, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(alertEl()?.textContent).toContain('changed somewhere else');
    expect(texts()).toEqual(['First', 'Second']);
    expect(toastText()).toBe('');

    removeButtons()[0].click();
    http.expectOne('/api/collections/3/items/7').flush(null);
    await fixture.whenStable();
    expect(alertEl()).toBeNull();
    expect(texts()).toEqual(['Second']);
  });
});
