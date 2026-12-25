import { Component, ElementRef, afterNextRender, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppHeader } from '../../../shared/ui/app-header/app-header';
import { Quote } from '../data/quote.model';
import { QuotesStore } from '../data/quotes-store';
import { QuoteForm } from '../quote-form/quote-form';

@Component({
  selector: 'app-quote-new',
  imports: [AppHeader, QuoteForm, RouterLink],
  templateUrl: './quote-new.html',
  styleUrl: './quote-new.css',
})
export class QuoteNew {
  private readonly store = inject(QuotesStore);
  private readonly router = inject(Router);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  constructor() {
    afterNextRender(() => {
      document.documentElement.scrollTop = 0;
      this.heading().nativeElement.focus();
    });
  }

  onCreated(quote: Quote): void {
    this.store.invalidate();
    this.store.showNotice('Quote added successfully');
    // replaceUrl: Back from the list should not reopen the form.
    void this.router.navigate(['/'], { replaceUrl: true });
  }
}
