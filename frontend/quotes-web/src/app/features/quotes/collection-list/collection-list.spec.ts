import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { errorInterceptor } from '../../../core/interceptors/error-interceptor';
import { QuotesStore } from '../data/quotes-store';
import { CollectionList } from './collection-list';

describe('CollectionList', () => {
  let fixture: ComponentFixture<CollectionList>;
  let http: HttpTestingController;

  async function setup(): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CollectionList);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => http.verify());

  it('render_requestPending_announcesLoading', async () => {
    const el = await setup();

    expect(el.querySelector('.collections__status')?.textContent).toContain('Loading');
    http.expectOne('/api/collections');
  });

  it('render_collectionsLoaded_linksToEachWithItsCount', async () => {
    const el = await setup();
    http.expectOne('/api/collections').flush([
      { id: 3, name: 'Favourites', quoteIds: [7] },
      { id: 4, name: 'Later', quoteIds: [] },
    ]);
    await fixture.whenStable();

    const links = [...el.querySelectorAll('.collections__item')];
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/collections/3', '/collections/4']);
    expect(links.map((a) => a.querySelector('.collections__count')?.textContent)).toEqual([
      '1 quote',
      '0 quotes',
    ]);
  });

  it('render_noCollections_offersToCreateOne', async () => {
    const el = await setup();
    http.expectOne('/api/collections').flush([]);
    await fixture.whenStable();

    expect(el.querySelector('.collections__empty')?.textContent).toContain('Create one');
  });

  it('render_page_linksToTheCreatePage', async () => {
    const el = await setup();
    http.expectOne('/api/collections');

    expect(el.querySelector('.collections__create')?.getAttribute('href')).toBe('/collections/new');
  });

  it('render_afterCreating_showsTheToastOnce', async () => {
    await setup();
    http.expectOne('/api/collections');
    TestBed.inject(QuotesStore).showNotice('Collection created successfully');
    const toastAfterOpening = async () => {
      const page = TestBed.createComponent(CollectionList);
      await page.whenStable();
      http.expectOne('/api/collections');
      return page.nativeElement.querySelector('.toast__message').textContent.trim();
    };

    expect(await toastAfterOpening()).toBe('Collection created successfully');
    expect(await toastAfterOpening()).toBe('');
  });

  it('load_failsThenRetried_showsTheCollections', async () => {
    const el = await setup();
    http
      .expectOne('/api/collections')
      .flush('SQL exploded', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Something went wrong');
    expect(el.textContent).not.toContain('SQL exploded');

    (el.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    http.expectOne('/api/collections').flush([{ id: 3, name: 'Favourites', quoteIds: [] }]);
    await fixture.whenStable();

    expect(el.querySelector('[role="alert"]')).toBeNull();
    expect(el.querySelectorAll('.collections__item')).toHaveLength(1);
  });
});
