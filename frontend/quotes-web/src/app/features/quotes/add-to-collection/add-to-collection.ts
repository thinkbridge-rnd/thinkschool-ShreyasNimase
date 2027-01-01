import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { toAppError } from '../../../core/errors/app-error';
import { collectionErrorText } from '../data/collection-error';
import { CollectionSummary, MAX_COLLECTION_QUOTES } from '../data/collection.model';
import { CollectionsApi } from '../data/collections-api';

@Component({
  selector: 'app-add-to-collection',
  imports: [RouterLink],
  templateUrl: './add-to-collection.html',
  styleUrl: './add-to-collection.css',
})
export class AddToCollection {
  private readonly api = inject(CollectionsApi);
  private readonly injector = inject(Injector);
  private destroyed = false;
  private loading?: Subscription;

  private readonly toggleButton = viewChild.required<ElementRef<HTMLButtonElement>>('toggleButton');

  readonly quoteId = input.required<number>();
  /** The name of the collection the quote was added to. */
  readonly added = output<string>();

  readonly open = signal(false);
  readonly status = signal<'loading' | 'error' | 'success'>('loading');
  readonly collections = signal<CollectionSummary[]>([]);
  readonly loadError = signal('');
  readonly saving = signal(false);
  readonly saveError = signal('');

  readonly statusText = computed(() => {
    if (this.saving()) {
      return 'Saving…';
    }
    return this.open() && this.status() === 'loading' ? 'Loading your collections…' : '';
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.loading?.unsubscribe();
    });
  }

  toggle(): void {
    this.open.update((open) => !open);
    if (this.open()) {
      this.saveError.set('');
      this.load();
    }
  }

  load(): void {
    this.status.set('loading');
    this.fetch((error) => {
      this.loadError.set(collectionErrorText(error));
      this.status.set('error');
    });
  }

  /** Why the quote can't be added, or '' when it can. */
  blocked(collection: CollectionSummary): string {
    if (collection.quoteIds.includes(this.quoteId())) {
      return 'Already added';
    }
    return collection.quoteIds.length >= MAX_COLLECTION_QUOTES ? 'Full' : '';
  }

  add(collection: CollectionSummary): void {
    if (this.saving() || this.blocked(collection) !== '') {
      return;
    }
    this.saving.set(true);
    this.saveError.set('');
    this.api.addQuote(collection.id, this.quoteId()).subscribe({
      next: () => {
        this.saving.set(false);
        if (this.destroyed) {
          return;
        }
        this.open.set(false);
        this.added.emit(collection.name);
        afterNextRender(() => this.toggleButton().nativeElement.focus(), {
          injector: this.injector,
        });
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.handleAddError(error);
      },
    });
  }

  private handleAddError(error: unknown): void {
    const { status } = toAppError(error);
    this.saveError.set(
      status === 400
        ? 'This quote may already be in that collection, or the collection is full.'
        : collectionErrorText(error),
    );
    if (!this.destroyed && [400, 404, 409].includes(status)) {
      // The list on screen is out of date. If this fails too, the message above is enough.
      this.fetch(() => undefined);
    }
  }

  private fetch(onError: (error: unknown) => void): void {
    this.loading?.unsubscribe();
    this.loading = this.api.list().subscribe({
      next: (collections) => {
        this.collections.set(collections);
        this.status.set('success');
      },
      error: onError,
    });
  }
}
