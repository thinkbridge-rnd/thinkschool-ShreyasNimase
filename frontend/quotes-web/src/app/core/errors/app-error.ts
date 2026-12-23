import { HttpErrorResponse } from '@angular/common/http';

export type AppErrorKind =
  | 'network'
  | 'validation'
  | 'unauthorized'
  | 'forbidden'
  | 'notFound'
  | 'server'
  | 'unknown';

export interface AppError {
  kind: AppErrorKind;
  status: number;
  message: string;
  /** Field names and server strings from a ValidationProblemDetails. Never render the strings. */
  errors?: Record<string, string[]>;
}

const MESSAGES: Record<AppErrorKind, string> = {
  network: "We couldn't reach the server. Check your connection and try again.",
  validation: "Some details weren't accepted. Check them and try again.",
  unauthorized: 'You are not signed in, or your session has ended. Log in and try again.',
  forbidden: 'Your account is not allowed to do that.',
  notFound: "We couldn't find that. It may have been removed.",
  server: 'Something went wrong on our side. Please try again.',
  unknown: 'Something went wrong. Please try again.',
};

function kindOf(status: number): AppErrorKind {
  switch (status) {
    case 0:
      return 'network';
    case 400:
      return 'validation';
    case 401:
      return 'unauthorized';
    case 403:
      return 'forbidden';
    case 404:
      return 'notFound';
    default:
      return status >= 500 ? 'server' : 'unknown';
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

// The body may be null, a string (non-JSON) or a ProblemDetails with or without errors.
function fieldErrors(body: unknown): Record<string, string[]> | undefined {
  if (!isRecord(body) || !isRecord(body['errors'])) {
    return undefined;
  }
  const entries = Object.entries(body['errors']).filter(
    (entry): entry is [string, string[]] =>
      Array.isArray(entry[1]) && entry[1].every((message) => typeof message === 'string'),
  );
  return entries.length > 0 ? Object.fromEntries(entries) : undefined;
}

function isAppError(value: unknown): value is AppError {
  return isRecord(value) && typeof value['kind'] === 'string' && value['kind'] in MESSAGES;
}

export function toAppError(error: unknown): AppError {
  if (isAppError(error)) {
    return error;
  }
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  const kind = kindOf(status);
  const appError: AppError = { kind, status: Math.max(status, 0), message: MESSAGES[kind] };
  const errors =
    kind === 'validation' ? fieldErrors((error as HttpErrorResponse).error) : undefined;
  return errors ? { ...appError, errors } : appError;
}
