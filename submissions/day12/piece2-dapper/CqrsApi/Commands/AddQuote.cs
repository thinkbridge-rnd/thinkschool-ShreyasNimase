using MediatR;
using Microsoft.EntityFrameworkCore;

public enum AddQuoteStatus { Created, AuthorNotFound, InvalidText }

public record AddQuoteCommand(int AuthorId, string Text) : IRequest<AddQuoteResult>;

public record AddQuoteResult(AddQuoteStatus Status, int? QuoteId = null, string? Error = null);

public class AddQuoteHandler : IRequestHandler<AddQuoteCommand, AddQuoteResult>
{
    private readonly CqrsDbContext _db;

    public AddQuoteHandler(CqrsDbContext db)
    {
        _db = db;
    }

    public async Task<AddQuoteResult> Handle(AddQuoteCommand command, CancellationToken ct)
    {
        // validation: the write side enforces the rules
        var text = command.Text?.Trim() ?? "";
        if (text.Length < 1 || text.Length > 1000)
        {
            return new AddQuoteResult(AddQuoteStatus.InvalidText, Error: "Text must be 1 to 1000 characters.");
        }

        var authorExists = await _db.Authors.AnyAsync(a => a.AuthorId == command.AuthorId, ct);
        if (!authorExists)
        {
            return new AddQuoteResult(AddQuoteStatus.AuthorNotFound, Error: "Author not found.");
        }

        // write: a normal tracked entity saved to the normalized table
        var quote = new Quote
        {
            AuthorId = command.AuthorId,
            Text = text,
            CreatedAt = DateTime.UtcNow
        };
        _db.Quotes.Add(quote);
        await _db.SaveChangesAsync(ct);

        return new AddQuoteResult(AddQuoteStatus.Created, quote.QuoteId);
    }
}