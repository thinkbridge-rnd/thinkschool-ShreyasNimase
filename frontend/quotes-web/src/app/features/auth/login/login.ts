import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  ElementRef,
  Injector,
  OnInit,
  afterNextRender,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { Auth } from '../../../core/auth/auth';

type FieldName = 'email' | 'password';

function notBlank(control: AbstractControl) {
  return (control.value as string).trim() === '' ? { required: true } : null;
}

// Prevents an open redirect.
function safeReturnUrl(url: string | null): string {
  return url?.startsWith('/') && !url.startsWith('//') ? url : '/';
}

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login implements OnInit {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);

  private readonly params = new URLSearchParams(this.router.url.split('?')[1] ?? '');
  private readonly returnUrl = safeReturnUrl(this.params.get('returnUrl'));
  readonly forAddQuote = this.params.get('reason') === 'add-quote';

  private readonly emailInput = viewChild.required<ElementRef<HTMLInputElement>>('emailInput');
  private readonly passwordInput =
    viewChild.required<ElementRef<HTMLInputElement>>('passwordInput');

  readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: notBlank }),
    password: new FormControl('', { nonNullable: true, validators: Validators.required }),
  });

  readonly showPassword = signal(false);
  readonly submitted = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');

  ngOnInit(): void {
    this.focus(() => this.emailInput());
  }

  showError(name: FieldName): boolean {
    const control = this.form.controls[name];
    return control.invalid && (control.touched || this.submitted());
  }

  togglePassword(): void {
    this.showPassword.update((shown) => !shown);
  }

  submit(): void {
    if (this.submitting()) {
      return;
    }
    this.submitted.set(true);
    this.errorMessage.set('');
    if (this.form.invalid) {
      const invalidEmail = this.form.controls.email.invalid;
      this.focus(() => (invalidEmail ? this.emailInput() : this.passwordInput()));
      return;
    }

    const { email, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.auth.signIn(email.trim(), password).subscribe({
      next: () => {
        void this.router.navigateByUrl(this.returnUrl, {
          state: { openAddForm: this.forAddQuote },
        });
      },
      error: (error: unknown) => {
        this.submitting.set(false);
        this.errorMessage.set(
          error instanceof HttpErrorResponse && error.status === 401
            ? 'The email or password is wrong.'
            : "We couldn't sign you in. Check your connection and try again.",
        );
      },
    });
  }

  private focus(target: () => ElementRef<HTMLElement>): void {
    afterNextRender(() => target().nativeElement.focus(), { injector: this.injector });
  }
}
