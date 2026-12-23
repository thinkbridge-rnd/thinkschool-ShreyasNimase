namespace QuotesApi.Models;

public sealed record QuoteResult(Quote? Quote, string? Field, string? Error);

public sealed class Quote
{
    public const int MaxAuthorLength = 200;
    public const int MaxTextLength = 1000;

    private Quote() { }

    public int Id { get; private set; }
    public string Author { get; private set; } = "";
    public string Text { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public Guid OwnerId { get; private set; }

    public static QuoteResult Create(string? author, string? text, DateTime createdAtUtc, Guid? ownerId)
    {
        author = author?.Trim() ?? "";
        text = text?.Trim() ?? "";

        if (author.Length < 1 || author.Length > MaxAuthorLength)
            return new QuoteResult(null, "author", $"Author must be 1 to {MaxAuthorLength} characters.");
        if (text.Length < 1 || text.Length > MaxTextLength)
            return new QuoteResult(null, "text", $"Text must be 1 to {MaxTextLength} characters.");
        if (ownerId is not { } owner || owner == Guid.Empty)
            return new QuoteResult(null, "ownerId", "OwnerId is required.");

        return new QuoteResult(
            new Quote { Author = author, Text = text, CreatedAtUtc = createdAtUtc, OwnerId = owner },
            null,
            null);
    }

    public void Delete()
    {
        if (IsDeleted)
            throw new DomainException($"Quote {Id} is already deleted.");

        IsDeleted = true;
    }
}
