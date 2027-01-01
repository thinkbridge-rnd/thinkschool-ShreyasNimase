import { toAppError } from '../../../core/errors/app-error';

export function collectionErrorText(error: unknown): string {
  const { status, message } = toAppError(error);
  switch (status) {
    case 403:
      return "You can't use this collection.";
    case 409:
      return 'That collection changed somewhere else. Try again.';
    default:
      return message;
  }
}
