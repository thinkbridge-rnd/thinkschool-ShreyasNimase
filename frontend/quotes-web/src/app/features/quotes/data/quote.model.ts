export interface NewQuote {
  author: string;
  text: string;
}

export interface Quote {
  id: number;
  author: string;
  text: string;
  createdAtUtc: string;
}

export interface QuoteDetails extends Quote {
  ownerId: string;
}

export interface QuotePage {
  items: Quote[];
  total: number;
}
