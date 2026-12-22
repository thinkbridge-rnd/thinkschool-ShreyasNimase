import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
} from '@angular/forms';

import { QuotesApi } from '../data/quotes-api';

// Keep in step with Quote.MaxAuthorLength and Quote.MaxTextLength in the API.
export const MAX_AUTHOR_LENGTH = 200;
export const MAX_TEXT_LENGTH = 1000;

type FieldName = 'author' | 'text';

function trimmedLength(max: number): ValidatorFn {
  return (control: AbstractControl) => {
    const length = (control.value as string).trim().length;
    if (length === 0) {
      return { required: true };
    }
    return length > max ? { tooLong: true } : null;
  };
}

function limitMessage(label: string, length: number, max: number): string {
  if (length > max) {
    return `${label} is over the ${max} character limit.`;
  }
  return length >= max * 0.9 ? `${label} is close to the ${max} character limit.` : '';
}

@Component({
  selector: 'app-quote-form',
  imports: [ReactiveFormsModule],
  templateUrl: './quote-form.html',
  styleUrl: './quote-form.css',
})
export class QuoteForm {
  private readonly api = inject(QuotesApi);
  private readonly injector = inject(Injector);

  private readonly authorInput = viewChild.required<ElementRef<HTMLInputElement>>('authorInput');
  private readonly textInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('textInput');

  readonly created = output<void>();

  readonly maxAuthor = MAX_AUTHOR_LENGTH;
  readonly maxText = MAX_TEXT_LENGTH;

  readonly form = new FormGroup({
    author: new FormControl('', {
      nonNullable: true,
      validators: trimmedLength(MAX_AUTHOR_LENGTH),
    }),
    text: new FormControl('', { nonNullable: true, validators: trimmedLength(MAX_TEXT_LENGTH) }),
  });

  readonly submitted = signal(false);
  readonly submitting = signal(false);
  readonly successMessage = signal('');
  readonly errorMessage = signal('');

  private readonly authorValue = toSignal(this.form.controls.author.valueChanges, {
    initialValue: '',
  });
  private readonly textValue = toSignal(this.form.controls.text.valueChanges, { initialValue: '' });

  readonly authorLength = computed(() => this.authorValue().trim().length);
  readonly textLength = computed(() => this.textValue().trim().length);

  readonly authorLimit = computed(() =>
    limitMessage('Author', this.authorLength(), MAX_AUTHOR_LENGTH),
  );
  readonly textLimit = computed(() =>
    limitMessage('Quote text', this.textLength(), MAX_TEXT_LENGTH),
  );

  showError(name: FieldName): boolean {
    const control = this.form.controls[name];
    return control.invalid && (control.touched || this.submitted());
  }

  errorText(name: FieldName): string {
    const label = name === 'author' ? 'Author' : 'Quote text';
    const max = name === 'author' ? MAX_AUTHOR_LENGTH : MAX_TEXT_LENGTH;
    const control = this.form.controls[name];
    if (control.hasError('required')) {
      return `${label} is required.`;
    }
    if (control.hasError('tooLong')) {
      return `${label} must be ${max} characters or fewer.`;
    }
    return `The server did not accept this. ${label} must be 1 to ${max} characters.`;
  }

  describedBy(name: FieldName): string {
    return this.showError(name) ? `quote-${name}-error quote-${name}-count` : `quote-${name}-count`;
  }

  submit(): void {
    if (this.submitting()) {
      return;
    }
    this.submitted.set(true);
    this.successMessage.set('');
    this.errorMessage.set('');
    if (this.form.invalid) {
      this.focusFirstInvalid();
      return;
    }

    const { author, text } = this.form.getRawValue();
    this.submitting.set(true);
    this.api.create({ author: author.trim(), text: text.trim() }).subscribe({
      next: (quote) => {
        this.submitting.set(false);
        this.submitted.set(false);
        this.form.reset();
        this.successMessage.set(
          `Quote #${quote.id} added. The list shows oldest first, so it may be on a later page.`,
        );
        this.focus(this.authorInput().nativeElement);
        this.created.emit();
      },
      error: (error: unknown) => {
        this.submitting.set(false);
        this.handleError(error);
      },
    });
  }

  private handleError(error: unknown): void {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === 400 && this.markServerErrors(error as HttpErrorResponse)) {
      this.focusFirstInvalid();
      return;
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
  }

  private markServerErrors(response: HttpErrorResponse): boolean {
    const errors = (response.error as { errors?: Record<string, unknown> } | null)?.errors;
    const names = (['author', 'text'] as const).filter((name) => errors?.[name] !== undefined);
    names.forEach((name) => this.form.controls[name].setErrors({ server: true }));
    return names.length > 0;
  }

  private focusFirstInvalid(): void {
    const input = this.form.controls.author.invalid ? this.authorInput() : this.textInput();
    this.focus(input.nativeElement);
  }

  private focus(element: HTMLElement): void {
    afterNextRender(() => element.focus(), { injector: this.injector });
  }
}
