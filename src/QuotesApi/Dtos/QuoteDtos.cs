using QuotesApi.Models;

namespace QuotesApi.Dtos;

public record CreateQuoteRequest(string? Author, string? Text);

public record QuoteResponse(int Id, string Author, string Text, DateTime CreatedAtUtc)
{
    public static QuoteResponse From(Quote q) => new(q.Id, q.Author, q.Text, q.CreatedAtUtc);
}

public record QuoteDetailResponse(int Id, string Author, string Text, DateTime CreatedAtUtc, Guid OwnerId)
{
    public static QuoteDetailResponse From(Quote q) => new(q.Id, q.Author, q.Text, q.CreatedAtUtc, q.OwnerId);
}

public record CollectionResponse(int Id, string Name, IReadOnlyList<QuoteResponse> Quotes);

public record CollectionSummaryResponse(int Id, string Name, IReadOnlyList<int> QuoteIds);
