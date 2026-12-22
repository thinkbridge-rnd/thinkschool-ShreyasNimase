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
