import { Component } from '@angular/core';

import { QuoteList } from './features/quotes/quote-list/quote-list';

@Component({
  selector: 'app-root',
  imports: [QuoteList],
  template: '<main><app-quote-list /></main>',
})
export class App {}
