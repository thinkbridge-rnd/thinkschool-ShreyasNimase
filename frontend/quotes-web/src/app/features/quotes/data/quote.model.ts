/** Matches QuoteResponse in src/QuotesApi/Dtos/QuoteDtos.cs (camelCase on the wire). */
export interface Quote {
  id: number;
  author: string;
  text: string;
  /** ISO 8601 string, kept as a string because JSON has no date type. */
  createdAtUtc: string;
}
