import {
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { toAppError } from '../../../core/errors/app-error';
import { scrollAreaOf } from '../../../shared/ui/scroll-area';
import { collectionErrorText } from '../data/collection-error';
import { COLLECTION_NAME_ERROR, collectionNameLength } from '../data/collection-name';
import { CollectionSummary, MAX_COLLECTION_NAME } from '../data/collection.model';
import { CollectionsApi } from '../data/collections-api';
import { parseId } from '../data/parse-id';
import { QuotesStore } from '../data/quotes-store';

@Component({
  selector: 'app-collection-new',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './collection-new.html',
  styleUrl: './collection-new.css',
})
export class CollectionNew {
  private readonly api = inject(CollectionsApi);
  private readonly store = inject(QuotesStore);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private destroyed = false;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly nameInput = viewChild.required<ElementRef<HTMLInputElement>>('nameInput');

  /** From ?quoteId=: the quote to add once the collection exists. */
  readonly quoteId = input<string>();
  readonly quoteToAdd = computed(() => parseId(this.quoteId() ?? ''));
  readonly backUrl = computed(() => {
    const id = this.quoteToAdd();
    return id === null ? '/collections' : `/quotes/${id}`;
  });

  readonly maxName = MAX_COLLECTION_NAME;
  readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: collectionNameLength }),
  });
  readonly saving = signal(false);
  readonly nameError = signal('');
  readonly errorMessage = signal('');
  /** Set when only adding the quote is left, so a retry doesn't create it twice. */
  readonly created = signal<CollectionSummary | null>(null);

  private readonly name = toSignal(this.form.controls.name.valueChanges, { initialValue: '' });
  readonly nameLength = computed(() => this.name().trim().length);

  constructor() {
    inject(DestroyRef).onDestroy(() => (this.destroyed = true));
    afterNextRender(() => {
      const area = scrollAreaOf(this.host.nativeElement);
      if (area !== null) {
        area.scrollTop = 0;
      }
      this.heading().nativeElement.focus();
    });
  }

  submit(): void {
    if (this.saving()) {
      return;
    }
    this.nameError.set('');
    this.errorMessage.set('');
    const created = this.created();
    if (created !== null) {
      this.addQuoteOrFinish(created);
      return;
    }
    if (this.form.invalid) {
      this.showNameError();
      return;
    }
    this.saving.set(true);
    this.api.create(this.form.getRawValue().name.trim()).subscribe({
      next: (collection) => this.addQuoteOrFinish(collection),
      error: (error: unknown) => {
        this.saving.set(false);
        if (toAppError(error).errors?.['name'] !== undefined) {
          this.showNameError();
          return;
        }
        this.errorMessage.set(collectionErrorText(error));
      },
    });
  }

  private addQuoteOrFinish(collection: CollectionSummary): void {
    const quoteId = this.quoteToAdd();
    if (quoteId === null) {
      this.finish('Collection created successfully');
      return;
    }
    const added = `Added to “${collection.name}”.`;
    this.saving.set(true);
    this.api.addQuote(collection.id, quoteId).subscribe({
      next: () => this.finish(added),
      error: (error: unknown) => {
        // In a new collection, 400 can only mean an earlier try did add the quote.
        if (toAppError(error).status === 400) {
          this.finish(added);
          return;
        }
        this.saving.set(false);
        this.created.set(collection);
        this.errorMessage.set(
          `“${collection.name}” was created, but the quote wasn't added. ${collectionErrorText(error)}`,
        );
      },
    });
  }

  private finish(notice: string): void {
    // The user already went somewhere else, so don't pull them back.
    if (this.destroyed) {
      return;
    }
    this.store.showNotice(notice);
    // replaceUrl: Back should not reopen the form.
    void this.router.navigateByUrl(this.backUrl(), { replaceUrl: true });
  }

  private showNameError(): void {
    this.nameError.set(COLLECTION_NAME_ERROR);
    this.nameInput().nativeElement.focus();
  }
}
