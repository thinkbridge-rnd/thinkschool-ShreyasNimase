import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, map, of, startWith, switchMap } from 'rxjs';

import { toAppError } from '../../../core/errors/app-error';
import { scrollAreaOf } from '../../../shared/ui/scroll-area';
import { Toast, ToastTone } from '../../../shared/ui/toast/toast';
import { collectionErrorText } from '../data/collection-error';
import { CollectionDetails } from '../data/collection.model';
import { CollectionsApi } from '../data/collections-api';
import { parseId } from '../data/parse-id';
import { QuotesStore } from '../data/quotes-store';

type CollectionState =
  | { status: 'loading' }
  | { status: 'success'; collection: CollectionDetails }
  | { status: 'error'; message: string; canRetry: boolean };

const INVALID: CollectionState = {
  status: 'error',
  message: "That collection link isn't valid. Go back and pick one from your collections.",
  canRetry: false,
};

@Component({
  selector: 'app-collection-detail',
  imports: [RouterLink, Toast],
  templateUrl: './collection-detail.html',
  styleUrl: './collection-detail.css',
})
export class CollectionDetail {
  private readonly api = inject(CollectionsApi);
  private readonly store = inject(QuotesStore);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private destroyed = false;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly deleteButton = viewChild<ElementRef<HTMLButtonElement>>('deleteButton');
  private readonly deleteDialog = viewChild<ElementRef<HTMLDialogElement>>('deleteDialog');
  private readonly removeButtons = viewChildren<ElementRef<HTMLButtonElement>>('removeButton');

  readonly collectionId = input.required<string>();

  private readonly attempt = signal(0);
  private readonly request = computed(() => ({
    id: parseId(this.collectionId()),
    attempt: this.attempt(),
  }));

  readonly state = signal<CollectionState>({ status: 'loading' });
  readonly collection = computed(() => {
    const state = this.state();
    return state.status === 'success' ? state.collection : null;
  });
  readonly failure = computed(() => {
    const state = this.state();
    return state.status === 'error' ? state : null;
  });

  readonly removing = signal(false);
  readonly removeError = signal('');
  readonly deletion = signal<{ deleting: boolean; error: string } | null>(null);
  readonly notice = signal('');
  readonly noticeTone = signal<ToastTone>('success');

  constructor() {
    const title = inject(Title);
    inject(DestroyRef).onDestroy(() => (this.destroyed = true));

    toObservable(this.request)
      .pipe(
        switchMap(({ id }) => (id === null ? of(INVALID) : this.fetch(id))),
        takeUntilDestroyed(),
      )
      .subscribe((state) => {
        this.removeError.set('');
        this.deletion.set(null);
        this.state.set(state);
      });

    effect(() => title.setTitle(this.collection()?.name ?? 'Collection'));

    afterNextRender(() => {
      const area = scrollAreaOf(this.host.nativeElement);
      if (area !== null) {
        area.scrollTop = 0;
      }
      this.heading().nativeElement.focus();
    });
  }

  retry(): void {
    this.attempt.update((n) => n + 1);
  }

  remove(collectionId: number, quoteId: number): void {
    if (this.removing()) {
      return;
    }
    this.removing.set(true);
    this.removeError.set('');
    this.api.removeQuote(collectionId, quoteId).subscribe({
      next: () => this.afterRemove(collectionId, quoteId, 'success', 'Quote removed.'),
      error: (error: unknown) => {
        // The API answers 400 only when the quote is no longer in the collection.
        if (toAppError(error).status === 400) {
          this.afterRemove(collectionId, quoteId, 'notice', 'That quote was already removed.');
          return;
        }
        this.removing.set(false);
        if (this.collection()?.id === collectionId) {
          this.removeError.set(collectionErrorText(error));
        }
      },
    });
  }

  askDelete(): void {
    this.deletion.set({ deleting: false, error: '' });
    this.showDialogAfterRender();
  }

  cancelDelete(): void {
    if (this.deletion()?.deleting) {
      return;
    }
    this.deletion.set(null);
    afterNextRender(() => this.deleteButton()?.nativeElement.focus(), { injector: this.injector });
  }

  confirmDelete(id: number): void {
    if (this.deletion()?.deleting) {
      return;
    }
    this.deletion.set({ deleting: true, error: '' });
    this.api.delete(id).subscribe({
      next: () => this.afterDelete(id),
      error: (error: unknown) => {
        // Already gone is the result the user asked for.
        if (toAppError(error).kind === 'notFound') {
          this.afterDelete(id);
          return;
        }
        if (!this.destroyed && this.collection()?.id === id) {
          this.deletion.set({ deleting: false, error: collectionErrorText(error) });
          this.showDialogAfterRender();
        }
      },
    });
  }

  private afterDelete(id: number): void {
    if (this.destroyed || this.collection()?.id !== id) {
      return;
    }
    this.store.showNotice('Collection deleted.');
    void this.router.navigate(['/collections']);
  }

  private showDialogAfterRender(): void {
    afterNextRender(
      () => {
        const dialog = this.deleteDialog()?.nativeElement;
        // A second Escape can close it even while deleting, so an error may need to reopen it.
        if (dialog && !dialog.open) {
          dialog.showModal();
        }
      },
      { injector: this.injector },
    );
  }

  private fetch(id: number): Observable<CollectionState> {
    return this.api.get(id).pipe(
      map((collection): CollectionState => ({ status: 'success', collection })),
      catchError((error: unknown) => {
        const { kind } = toAppError(error);
        return of<CollectionState>({
          status: 'error',
          message: collectionErrorText(error),
          canRetry: kind !== 'notFound' && kind !== 'forbidden',
        });
      }),
      startWith<CollectionState>({ status: 'loading' }),
    );
  }

  private afterRemove(collectionId: number, quoteId: number, tone: ToastTone, text: string): void {
    this.removing.set(false);
    const collection = this.collection();
    if (this.destroyed || collection?.id !== collectionId) {
      return;
    }
    const index = collection.quotes.findIndex((quote) => quote.id === quoteId);
    const quotes = collection.quotes.filter((quote) => quote.id !== quoteId);
    this.state.set({ status: 'success', collection: { ...collection, quotes } });
    this.noticeTone.set(tone);
    this.notice.set(text);
    // The pressed button is gone, so move focus to its neighbour or the heading.
    afterNextRender(
      () => {
        const next = this.removeButtons().at(Math.min(index, quotes.length - 1));
        (next ?? this.heading()).nativeElement.focus();
      },
      { injector: this.injector },
    );
  }
}
