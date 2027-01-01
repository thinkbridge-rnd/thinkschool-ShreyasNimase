import { Quote } from './quote.model';

// Keep in step with Collection in the API.
export const MIN_COLLECTION_NAME = 3;
export const MAX_COLLECTION_NAME = 80;
export const MAX_COLLECTION_QUOTES = 50;

export interface CollectionSummary {
  id: number;
  name: string;
  quoteIds: number[];
}

export interface CollectionDetails {
  id: number;
  name: string;
  quotes: Quote[];
}
