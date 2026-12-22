import { Routes } from '@angular/router';

import { QuoteList } from './features/quotes/quote-list/quote-list';

export const routes: Routes = [
  { path: '', component: QuoteList },
  { path: 'quotes', redirectTo: '' },
  {
    path: 'login',
    title: 'Log in',
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },
  { path: '**', redirectTo: '' },
];
