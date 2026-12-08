namespace QuotesApi.Dtos;

public record CreateQuoteRequest(string? Author, string? Text);
public record QuoteResponse(int Id, string Author, string Text, DateTime CreatedAtUtc);