import { Routes } from '@angular/router';

import { authGuard } from './core/auth/auth-guard';
import { QuoteList } from './features/quotes/quote-list/quote-list';

export const routes: Routes = [
  { path: '', component: QuoteList },
  { path: 'quotes', redirectTo: '' },
  // Must stay above quotes/:quoteId, or "new" is read as a quote id.
  {
    path: 'quotes/new',
    title: 'Create quote',
    canActivate: [authGuard],
    loadComponent: () => import('./features/quotes/quote-new/quote-new').then((m) => m.QuoteNew),
  },
  {
    path: 'quotes/:quoteId',
    title: 'Quote',
    loadComponent: () =>
      import('./features/quotes/quote-detail/quote-detail').then((m) => m.QuoteDetail),
  },
  {
    path: 'login',
    title: 'Log in',
    data: { header: false },
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },
  { path: '**', redirectTo: '' },
];
