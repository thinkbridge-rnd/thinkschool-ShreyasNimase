import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';

import { AppHeader } from './shared/ui/app-header/app-header';

@Component({
  selector: 'app-root',
  imports: [AppHeader, RouterOutlet],
  template:
    '@if (header()) { <app-header /> } <main><router-outlet /></main>',
  styleUrl: './app.css',
})
export class App {
  private readonly router = inject(Router);

  readonly header = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.deepestRouteData()['header'] !== false),
    ),
    { initialValue: true },
  );

  private deepestRouteData() {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) {
      route = route.firstChild;
    }
    return route.data;
  }
}
