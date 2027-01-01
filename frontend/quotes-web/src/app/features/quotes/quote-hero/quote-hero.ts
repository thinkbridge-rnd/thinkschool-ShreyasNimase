import { Component, inject, output } from '@angular/core';
import { Router } from '@angular/router';

import { Auth } from '../../../core/auth/auth';

@Component({
  selector: 'app-quote-hero',
  templateUrl: './quote-hero.html',
  styleUrl: './quote-hero.css',
})
export class QuoteHero {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);

  /** The message to show a signed-out visitor. */
  readonly signInRequired = output<string>();

  addQuote(): void {
    this.openSignedIn('/quotes/new', 'Log in required to add a quote.');
  }

  openCollections(): void {
    this.openSignedIn('/collections', 'Log in required to see your collections.');
  }

  private openSignedIn(url: string, signedOutMessage: string): void {
    if (this.auth.isSignedIn()) {
      void this.router.navigateByUrl(url);
      return;
    }
    this.signInRequired.emit(signedOutMessage);
  }
}
