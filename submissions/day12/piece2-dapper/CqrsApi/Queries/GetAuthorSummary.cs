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
