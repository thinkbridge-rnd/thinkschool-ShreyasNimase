import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  Injector,
  afterNextRender,
  computed,
  inject,
  output,
  signal,
} from '@angular/core';
import {
  FormField,
  FormRoot,
  TreeValidationResult,
  ValidationError,
  form,
  maxLengthError,
  requiredError,
  validate,
} from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';

import { NewQuote } from '../data/quote.model';
import { QuotesApi } from '../data/quotes-api';

// Must match Quote.MaxAuthorLength / MaxTextLength in the API.
const MAX_AUTHOR_LENGTH = 200;
const MAX_TEXT_LENGTH = 1000;

type FieldName = 'author' | 'text';

const FIELD_NAMES: readonly FieldName[] = ['author', 'text'];

const LABELS: Record<FieldName, string> = { author: 'Author', text: 'Quote text' };
const MAX_LENGTHS: Record<FieldName, number> = { author: MAX_AUTHOR_LENGTH, text: MAX_TEXT_LENGTH };

// The built-in required/maxLength do not trim, so "   " would pass and "a     " would fail.
function trimmedLengthError(raw: string, max: number) {
  const length = raw.trim().length;
  if (length === 0) {
    return requiredError();
  }
  return length > max ? maxLengthError(max) : null;
}

function limitMessage(label: string, length: number, max: number): string {
  if (length > max) {
    return `${label} is over the ${max} character limit.`;
  }
  return length >= max * 0.9 ? `${label} is close to the ${max} character limit.` : '';
}

@Component({
  selector: 'app-quote-form-signal',
  imports: [FormField, FormRoot],
  templateUrl: './quote-form-signal.html',
  styleUrl: './quote-form-signal.css',
})
export class QuoteFormSignal {
  private readonly api = inject(QuotesApi);
  private readonly injector = inject(Injector);

  readonly created = output<void>();

  readonly maxAuthor = MAX_AUTHOR_LENGTH;
  readonly maxText = MAX_TEXT_LENGTH;

  readonly model = signal<NewQuote>({ author: '', text: '' });

  readonly quoteForm = form(
    this.model,
    (path) => {
      validate(path.author, ({ value }) => trimmedLengthError(value(), MAX_AUTHOR_LENGTH));
      validate(path.text, ({ value }) => trimmedLengthError(value(), MAX_TEXT_LENGTH));
    },
    {
      injector: this.injector,
      submission: {
        action: () => this.createQuote(),
        onInvalid: () => this.focusFirstInvalid(),
      },
    },
  );

  readonly submitting = computed(() => this.quoteForm().submitting());
  readonly successMessage = signal('');
  readonly errorMessage = signal('');

  readonly authorLength = computed(() => this.model().author.trim().length);
  readonly textLength = computed(() => this.model().text.trim().length);

  readonly authorLimit = computed(() =>
    limitMessage(LABELS.author, this.authorLength(), MAX_AUTHOR_LENGTH),
  );
  readonly textLimit = computed(() =>
    limitMessage(LABELS.text, this.textLength(), MAX_TEXT_LENGTH),
  );

  showError(name: FieldName): boolean {
    const field = this.quoteForm[name]();
    return field.invalid() && field.touched();
  }

  errorText(name: FieldName): string {
    const label = LABELS[name];
    const max = MAX_LENGTHS[name];
    const kinds = this.quoteForm[name]()
      .errors()
      .map((error) => error.kind);
    if (kinds.includes('required')) {
      return `${label} is required.`;
    }
    if (kinds.includes('maxLength')) {
      return `${label} must be ${max} characters or fewer.`;
    }
    return `The server did not accept this. ${label} must be 1 to ${max} characters.`;
  }

  describedBy(name: FieldName): string {
    return this.showError(name)
      ? `sf-quote-${name}-error sf-quote-${name}-count`
      : `sf-quote-${name}-count`;
  }

  private async createQuote(): Promise<TreeValidationResult> {
    this.successMessage.set('');
    this.errorMessage.set('');
    const { author, text } = this.model();
    try {
      const quote = await firstValueFrom(
        this.api.create({ author: author.trim(), text: text.trim() }),
      );
      this.quoteForm().reset({ author: '', text: '' });
      this.successMessage.set(
        `Quote #${quote.id} added. The list shows oldest first, so it may be on a later page.`,
      );
      afterNextRender(() => this.quoteForm.author().focusBoundControl(), {
        injector: this.injector,
      });
      this.created.emit();
      return undefined;
    } catch (error: unknown) {
      return this.handleError(error);
    }
  }

  private handleError(error: unknown): TreeValidationResult {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === 400) {
      const serverErrors = this.serverErrors(error as HttpErrorResponse);
      if (serverErrors.length > 0) {
        afterNextRender(() => this.focusFirstInvalid(), { injector: this.injector });
        return serverErrors;
      }
    }
    if (status === 401) {
      this.errorMessage.set(
        'You are not signed in, or your session has ended. Log in and try again.',
      );
    } else if (status === 403) {
      this.errorMessage.set('Your account is not allowed to add quotes.');
    } else {
      this.errorMessage.set("We couldn't add the quote. Please try again.");
    }
    return undefined;
  }

  private serverErrors(response: HttpErrorResponse): ValidationError.WithFieldTree[] {
    const errors = (response.error as { errors?: Record<string, unknown> } | null)?.errors;
    return FIELD_NAMES.filter((name) => errors?.[name] !== undefined).map((name) => ({
      kind: 'server',
      fieldTree: this.quoteForm[name],
    }));
  }

  private focusFirstInvalid(): void {
    const name: FieldName = this.quoteForm.author().invalid() ? 'author' : 'text';
    this.quoteForm[name]().focusBoundControl();
  }
}
