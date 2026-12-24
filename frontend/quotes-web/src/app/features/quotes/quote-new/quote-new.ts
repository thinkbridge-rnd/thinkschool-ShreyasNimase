import { Component, ElementRef, afterNextRender, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';

import { QuotesStore } from '../data/quotes-store';
import { QuoteForm } from '../quote-form/quote-form';

@Component({
  selector: 'app-quote-new',
  imports: [QuoteForm, RouterLink],
  templateUrl: './quote-new.html',
  styleUrl: './quote-new.css',
})
export class QuoteNew {
  protected readonly store = inject(QuotesStore);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  constructor() {
    afterNextRender(() => this.heading().nativeElement.focus());
  }
}
