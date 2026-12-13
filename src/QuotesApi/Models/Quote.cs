namespace QuotesApi.Models;

public sealed record QuoteResult(Quote? Quote, string? Error);

public sealed class Quote
{
    public const int MaxAuthorLength = 200;
    public const int MaxTextLength = 1000;

    private Quote() { }   // used by EF Core

    public int Id { get; private set; }
    public string Author { get; private set; } = "";
    public string Text { get; private set; } = "";   // no setter or method changes this after Create
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public string OwnerId { get; private set; } = "";   // user id from the token ("sub" or "oid"), set once

    public static QuoteResult Create(string? author, string? text, DateTime createdAtUtc, string? ownerId)
    {
        author = author?.Trim() ?? "";
        text = text?.Trim() ?? "";

        if (author.Length < 1 || author.Length > MaxAuthorLength)
            return new QuoteResult(null, $"Author must be 1 to {MaxAuthorLength} characters.");
        if (text.Length < 1 || text.Length > MaxTextLength)
            return new QuoteResult(null, $"Text must be 1 to {MaxTextLength} characters.");
        if (string.IsNullOrWhiteSpace(ownerId))
            return new QuoteResult(null, "OwnerId is required.");

        return new QuoteResult(
            new Quote { Author = author, Text = text, CreatedAtUtc = createdAtUtc, OwnerId = ownerId },
            null);
    }

    public void Delete()
    {
        if (IsDeleted)
            throw new DomainException($"Quote {Id} is already deleted.");

        IsDeleted = true;
    }
}
