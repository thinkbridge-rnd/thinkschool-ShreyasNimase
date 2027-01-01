import {
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { scrollAreaOf } from '../../../shared/ui/scroll-area';
import { Toast } from '../../../shared/ui/toast/toast';
import { collectionErrorText } from '../data/collection-error';
import { CollectionSummary } from '../data/collection.model';
import { CollectionsApi } from '../data/collections-api';
import { QuotesStore } from '../data/quotes-store';

@Component({
  selector: 'app-collection-list',
  imports: [RouterLink, Toast],
  templateUrl: './collection-list.html',
  styleUrl: './collection-list.css',
})
export class CollectionList {
  private readonly api = inject(CollectionsApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly status = signal<'loading' | 'error' | 'success'>('loading');
  readonly collections = signal<CollectionSummary[]>([]);
  readonly errorMessage = signal('');
  readonly notice = signal('');

  constructor() {
    const notice = inject(QuotesStore).takeNotice();
    this.load();
    afterNextRender(() => {
      const area = scrollAreaOf(this.host.nativeElement);
      if (area !== null) {
        area.scrollTop = 0;
      }
      this.heading().nativeElement.focus();
      // Set after the first render, so screen readers announce it.
      this.notice.set(notice);
    });
  }

  load(): void {
    this.status.set('loading');
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (collections) => {
          this.collections.set(collections);
          this.status.set('success');
        },
        error: (error: unknown) => {
          this.errorMessage.set(collectionErrorText(error));
          this.status.set('error');
        },
      });
  }

  countText(collection: CollectionSummary): string {
    const count = collection.quoteIds.length;
    return count === 1 ? '1 quote' : `${count} quotes`;
  }
}
