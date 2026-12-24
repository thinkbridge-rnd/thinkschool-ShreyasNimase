import { Component, ElementRef, afterNextRender, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { Quote } from '../data/quote.model';
import { QuotesStore } from '../data/quotes-store';
import { QuoteForm } from '../quote-form/quote-form';

@Component({
  selector: 'app-quote-new',
  imports: [QuoteForm, RouterLink],
  templateUrl: './quote-new.html',
  styleUrl: './quote-new.css',
})
export class QuoteNew {
  private readonly store = inject(QuotesStore);
  private readonly router = inject(Router);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  constructor() {
    afterNextRender(() => this.heading().nativeElement.focus());
  }

  onCreated(quote: Quote): void {
    this.store.invalidate();
    this.store.showNotice(`Quote ${quote.id} added successfully`);
    // replaceUrl: Back from the list should not reopen the form.
    void this.router.navigate(['/'], { replaceUrl: true });
  }
}
