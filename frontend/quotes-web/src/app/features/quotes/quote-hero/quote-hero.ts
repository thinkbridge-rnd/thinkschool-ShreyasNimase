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

  readonly signInRequired = output<void>();

  addQuote(): void {
    if (this.auth.isSignedIn()) {
      void this.router.navigateByUrl('/quotes/new');
      return;
    }
    this.signInRequired.emit();
  }
}
