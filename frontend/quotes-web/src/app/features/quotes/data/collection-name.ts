import { AbstractControl } from '@angular/forms';

import { MAX_COLLECTION_NAME, MIN_COLLECTION_NAME } from './collection.model';

export const COLLECTION_NAME_ERROR = `The name must be ${MIN_COLLECTION_NAME} to ${MAX_COLLECTION_NAME} characters.`;

export function collectionNameLength(control: AbstractControl): { length: true } | null {
  const length = (control.value as string).trim().length;
  return length < MIN_COLLECTION_NAME || length > MAX_COLLECTION_NAME ? { length: true } : null;
}
