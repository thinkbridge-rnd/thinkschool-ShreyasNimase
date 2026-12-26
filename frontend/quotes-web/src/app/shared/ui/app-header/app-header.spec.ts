import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { fakeToken } from '../../../core/auth/fake-token';
import { AppHeader } from './app-header';

describe('AppHeader', () => {
  let fixture: ComponentFixture<AppHeader>;
  let http: HttpTestingController;

  function configure(): void {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  }

  function signIn(): void {
    TestBed.inject(Auth).signIn('ada@quotes.local', 'pw').subscribe();
    http
      .expectOne('/api/auth/login')
      .flush({ access_token: fakeToken('ada@quotes.local'), expires_in: 900 });
  }

  async function create(): Promise<HTMLElement> {
    fixture = TestBed.createComponent(AppHeader);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function avatar(el: HTMLElement): HTMLButtonElement {
    return el.querySelector('button.app-header__avatar') as HTMLButtonElement;
  }

  async function openMenu(el: HTMLElement): Promise<void> {
    avatar(el).click();
    await fixture.whenStable();
  }

  afterEach(() => http.verify());

  it('render_signedOut_showsOnlyTheLogoAndLogin', async () => {
    configure();
    const el = await create();

    expect(el.querySelector('.app-header__logo')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('.app-header__login')?.getAttribute('href')).toBe(
      '/login?returnUrl=%2F',
    );
    expect(el.querySelector('a[href="/quotes/new"]')).toBeNull();
    expect(el.querySelector('.app-header__avatar')).toBeNull();
    expect(el.querySelector('.app-header__logout')).toBeNull();
  });

  it('render_signedIn_showsOnlyTheAvatarWithTheMenuClosed', async () => {
    configure();
    signIn();
    const el = await create();

    const button = avatar(el);
    const aria = button.getAttributeNames().filter((name) => name.startsWith('aria-'));
    expect(aria.sort()).toEqual(['aria-controls', 'aria-expanded', 'aria-label']);
    expect(button.getAttribute('aria-label')).toBe('Account menu');
    expect(button.getAttribute('aria-controls')).toBe('account-menu');
    expect(button.getAttribute('aria-expanded')).toBe('false');
    expect(button.textContent?.trim()).toBe('A');
    expect(el.textContent).not.toContain('Authenticated Session');
    expect(el.textContent).not.toContain('ada@quotes.local');
    expect(el.querySelector('#account-menu')).toBeNull();
    expect(el.querySelector('.app-header__logout')).toBeNull();
    expect(el.querySelector('.app-header__login')).toBeNull();
    expect(el.querySelector('a[href="/quotes/new"]')).toBeNull();
  });

  it('toggleMenu_avatarClicked_showsTheFullEmailAndLogout', async () => {
    configure();
    signIn();
    const el = await create();

    await openMenu(el);

    expect(avatar(el).getAttribute('aria-expanded')).toBe('true');
    expect(el.querySelector('#account-menu .app-header__email')?.textContent?.trim()).toBe(
      'ada@quotes.local',
    );
    expect(el.querySelector('#account-menu .app-header__logout')?.textContent?.trim()).toBe(
      'Logout',
    );

    await openMenu(el);
    expect(avatar(el).getAttribute('aria-expanded')).toBe('false');
    expect(el.querySelector('#account-menu')).toBeNull();
  });

  it('onDocumentClick_clickInsideOrOutside_closesOnlyForOutside', async () => {
    configure();
    signIn();
    const el = await create();
    await openMenu(el);

    (el.querySelector('.app-header__email') as HTMLElement).click();
    await fixture.whenStable();
    const openAfterInside = el.querySelector('#account-menu') !== null;
    document.body.click();
    await fixture.whenStable();

    expect(openAfterInside).toBe(true);
    expect(el.querySelector('#account-menu')).toBeNull();
  });

  it('onEscape_menuOpen_closesItAndReturnsFocusToTheAvatar', async () => {
    configure();
    signIn();
    const el = await create();
    document.body.appendChild(el);
    await openMenu(el);
    (el.querySelector('.app-header__logout') as HTMLButtonElement).focus();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await fixture.whenStable();
    const focused = document.activeElement;
    el.remove();

    expect(el.querySelector('#account-menu')).toBeNull();
    expect(focused).toBe(avatar(el));
  });

  it('onFocusOut_focusLeavesTheMenu_closesIt', async () => {
    configure();
    signIn();
    const el = await create();
    await openMenu(el);

    const outside = document.createElement('button');
    (el.querySelector('.app-header__logout') as HTMLButtonElement).dispatchEvent(
      new FocusEvent('focusout', { bubbles: true, relatedTarget: outside }),
    );
    await fixture.whenStable();

    expect(el.querySelector('#account-menu')).toBeNull();
  });

  it('render_header_hasNoBackLink', async () => {
    configure();
    const el = await create();

    expect(el.querySelector('a.back-link')).toBeNull();
  });

  function toastText(el: HTMLElement): string {
    return el.querySelector('.toast__message')?.textContent?.trim() ?? '';
  }

  it('render_afterLogin_showsTheLoggedInToastUntilDismissed', async () => {
    configure();
    signIn();
    const el = await create();
    expect(toastText(el)).toBe('Logged in successfully');
    expect(el.querySelector('.toast--notice')).toBeNull();

    (el.querySelector('.toast__close') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(toastText(el)).toBe('');

    fixture.destroy();
    expect(toastText(await create())).toBe('');
  });

  it('render_afterAWrongPassword_showsNoToast', async () => {
    configure();
    TestBed.inject(Auth)
      .signIn('ada@quotes.local', 'wrong')
      .subscribe({ error: () => undefined });
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(toastText(await create())).toBe('');
  });

  it('logOut_onTheList_announcesLoggedOutAndStaysOnThePage', async () => {
    configure();
    signIn();
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/quotes');
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const el = await create();
    await openMenu(el);

    (el.querySelector('.app-header__logout') as HTMLButtonElement).click();
    http.expectOne('/api/auth/logout').flush(null);
    await fixture.whenStable();

    expect(navigate).not.toHaveBeenCalled();
    expect(el.querySelector('.toast__message')?.textContent?.trim()).toBe(
      'Logged out successfully',
    );
    expect(el.querySelector('.toast--notice')).toBeNull();
    expect(el.textContent).not.toContain('You are logged out.');

    (el.querySelector('.toast__close') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el.querySelector('.toast__message')?.textContent?.trim()).toBe('');
    expect(el.querySelector('.app-header__login')).not.toBeNull();
  });

  it('logOut_onAProtectedPage_goesToTheList', async () => {
    configure();
    signIn();
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/quotes/new');
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const el = await create();
    await openMenu(el);

    (el.querySelector('.app-header__logout') as HTMLButtonElement).click();
    http.expectOne('/api/auth/logout').flush(null);

    expect(navigate).toHaveBeenCalledExactlyOnceWith('/');
  });
});
