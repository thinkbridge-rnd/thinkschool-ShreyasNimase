# Day 12 piece1: Read models + CQRS-lite

Standalone project (CqrsApi, .NET 10, EF Core 10, MediatR 12) that splits one feature
into a write path and a read path. The main Quotes API is not touched. No event sourcing:
both paths use the same database.

## Feature
- Command: add a quote to an author. POST /api/authors/{authorId}/quotes
- Query: show an author summary. GET /api/authors/{authorId}/summary

## Write model (normalized)
Tables CqrsAuthors (AuthorId, Name) and CqrsQuotes (QuoteId, AuthorId, Text, CreatedAt).
AddQuoteHandler validates the text (1 to 1000 characters), checks the author exists, then
inserts a tracked Quote entity.

```csharp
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
```

## Read model (denormalized, projection-shaped)
AuthorSummaryView is one flat object: author name, quote count, latest quote and its date.
GetAuthorSummaryHandler uses AsNoTracking and a Select, so it runs one SQL statement.

```csharp
using MediatR;
using Microsoft.EntityFrameworkCore;

// READ MODEL: one flat object shaped for the screen (no entities, no navigation)
public record AuthorSummaryView(
    int AuthorId,
    string Name,
    int QuoteCount,
    string? LatestQuote,
    DateTime? LatestQuoteAt);

public record GetAuthorSummaryQuery(int AuthorId) : IRequest<AuthorSummaryView?>;

public class GetAuthorSummaryHandler : IRequestHandler<GetAuthorSummaryQuery, AuthorSummaryView?>
{
    private readonly CqrsDbContext _db;

    public GetAuthorSummaryHandler(CqrsDbContext db)
    {
        _db = db;
    }

    public async Task<AuthorSummaryView?> Handle(GetAuthorSummaryQuery query, CancellationToken ct)
    {
        // no tracking and a projection: one SELECT with only the columns the screen needs
        return await _db.Authors
            .AsNoTracking()
            .Where(a => a.AuthorId == query.AuthorId)
            .Select(a => new AuthorSummaryView(
                a.AuthorId,
                a.Name,
                a.Quotes.Count(),
                a.Quotes.OrderByDescending(q => q.CreatedAt).Select(q => q.Text).FirstOrDefault(),
                a.Quotes.OrderByDescending(q => q.CreatedAt).Select(q => (DateTime?)q.CreatedAt).FirstOrDefault()))
            .FirstOrDefaultAsync(ct);
    }
}
```

## Evidence (console_output.txt)
The run used author 2 (Maya Angelou).

| Step | Result |
|---|---|
| GET summary, author 2 | quoteCount 1, latestQuote "Nothing will work unless you do." |
| POST a quote | 201 Created, status Created, quoteId 4 |
| GET summary again | quoteCount 2, latestQuote "If you fell down yesterday, stand up today" |
| POST empty text | 400, InvalidText, "Text must be 1 to 1000 characters." |
| POST unknown author (999) | 404, AuthorNotFound, "Author not found." |

## SQL (sql_capture.txt)
- Command: an EXISTS check, then INSERT INTO [CqrsQuotes]. The EXISTS check ran for the
  unknown author too (no INSERT). The empty-text request ran no SQL at all.
- Query: one SELECT with the count and latest quote, no tracking.

Query (GET summary):

```sql
SELECT TOP(1) [c].[AuthorId], [c].[Name], (
    SELECT COUNT(*)
    FROM [CqrsQuotes] AS [c0]
    WHERE [c].[AuthorId] = [c0].[AuthorId]), (
    SELECT TOP(1) [c1].[Text]
    FROM [CqrsQuotes] AS [c1]
    WHERE [c].[AuthorId] = [c1].[AuthorId]
    ORDER BY [c1].[CreatedAt] DESC), (
    SELECT TOP(1) [c2].[CreatedAt]
    FROM [CqrsQuotes] AS [c2]
    WHERE [c].[AuthorId] = [c2].[AuthorId]
    ORDER BY [c2].[CreatedAt] DESC)
FROM [CqrsAuthors] AS [c]
WHERE [c].[AuthorId] = @query_AuthorId
```

Command (POST quote): EXISTS check, then INSERT:

```sql
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [CqrsAuthors] AS [c]
        WHERE [c].[AuthorId] = @command_AuthorId) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [CqrsQuotes] ([AuthorId], [CreatedAt], [Text])
OUTPUT INSERTED.[QuoteId]
VALUES (@p0, @p1, @p2);
```

## What got simpler by separating them
The write side only enforces rules and saves one entity, and the read side is a single flat
projection with exactly the columns the screen needs.

## What I learned
CQRS-lite just means separate paths: a command handler that validates and writes a normalized
entity, and a query handler that returns one flat read model using AsNoTracking and a
projection. MediatR keeps each handler small, so each does one job and the endpoints only send
a command or a query.

## What would break this
Both sides use the same database, so a write is visible to the next read immediately, but if
the read model were moved to a separate store it would become eventually consistent. Also, the
validation lives only in the command handler, so any code that wrote to the table directly
would bypass it.

## Files
- 00_cqrs_setup.sql: tables and sample data
- CqrsApi/: the project (Data/, Commands/, Queries/, Program.cs)
- console_output.txt, sql_capture.txt: evidence
