import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { Auth } from '../../../core/auth/auth';
import { Toast } from '../toast/toast';

@Component({
  selector: 'app-header',
  imports: [RouterLink, Toast],
  templateUrl: './app-header.html',
  styleUrl: './app-header.css',
  host: {
    '(document:click)': 'onDocumentClick($event)',
    '(document:keydown.escape)': 'onEscape()',
  },
})
export class AppHeader {
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  protected readonly auth = inject(Auth);

  private readonly account = viewChild<ElementRef<HTMLElement>>('account');
  private readonly avatar = viewChild<ElementRef<HTMLButtonElement>>('avatar');
  private readonly loginLink = viewChild<ElementRef<HTMLAnchorElement>>('login');

  readonly initial = computed(() => this.auth.email().charAt(0).toUpperCase());
  readonly loggedOut = signal(false);
  readonly menuOpen = signal(false);

  private readonly rendered = signal(false);

  readonly toastMessage = computed(() => {
    if (this.rendered() && this.auth.justSignedIn()) {
      return 'Logged in successfully';
    }
    return this.loggedOut() && !this.auth.isSignedIn() ? 'Logged out successfully' : '';
  });

  constructor() {
    // Filled after the first render so screen readers announce it.
    afterNextRender(() => this.rendered.set(true));
  }

  dismissToast(): void {
    this.loggedOut.set(false);
    this.auth.dismissSignInNotice();
  }

  toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  onDocumentClick(event: MouseEvent): void {
    const target = event.target;
    if (target instanceof Node && this.account()?.nativeElement.contains(target)) {
      return;
    }
    this.menuOpen.set(false);
  }

  onEscape(): void {
    if (!this.menuOpen()) {
      return;
    }
    this.menuOpen.set(false);
    this.avatar()?.nativeElement.focus();
  }

  onFocusOut(event: FocusEvent): void {
    const next = event.relatedTarget;
    // A null target (a click on plain text in the menu) is left to the document click.
    if (next instanceof Node && !this.account()?.nativeElement.contains(next)) {
      this.menuOpen.set(false);
    }
  }

  logOut(): void {
    this.menuOpen.set(false);
    this.auth.signOut();
    this.loggedOut.set(true);
    afterNextRender(() => this.loginLink()?.nativeElement.focus(), { injector: this.injector });
    const path = this.router.url.split('?')[0];
    // Other pages need a sign-in, so the list is the page the user lands on.
    if (path !== '/' && path !== '/quotes') {
      void this.router.navigateByUrl('/');
    }
  }
}
