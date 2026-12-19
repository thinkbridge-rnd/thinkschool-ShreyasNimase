using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;

public record DbSettings(string ConnectionString);

public record GetAuthorSummaryDapperQuery(int AuthorId, bool Tuned = false) : IRequest<AuthorSummaryView?>;

public class GetAuthorSummaryDapperHandler : IRequestHandler<GetAuthorSummaryDapperQuery, AuthorSummaryView?>
{
    // B: same shape as the SQL EF generated (copy it from your piece1 sql_capture.txt and rename the parameter to @AuthorId)
    private const string SameAsEfSql = @"
SELECT TOP(1) c.AuthorId, c.Name, (
    SELECT COUNT(*) FROM CqrsQuotes AS c0 WHERE c.AuthorId = c0.AuthorId) AS QuoteCount, (
    SELECT TOP(1) c1.Text FROM CqrsQuotes AS c1
    WHERE c.AuthorId = c1.AuthorId ORDER BY c1.CreatedAt DESC) AS LatestQuote, (
    SELECT TOP(1) c2.CreatedAt FROM CqrsQuotes AS c2
    WHERE c.AuthorId = c2.AuthorId ORDER BY c2.CreatedAt DESC) AS LatestQuoteAt
FROM CqrsAuthors AS c
WHERE c.AuthorId = @AuthorId";

    // C: hand-written, finds the latest row once instead of twice
    private const string TunedSql = @"
SELECT a.AuthorId, a.Name, c.QuoteCount, l.Text AS LatestQuote, l.CreatedAt AS LatestQuoteAt
FROM CqrsAuthors AS a
OUTER APPLY (SELECT COUNT(*) AS QuoteCount
             FROM CqrsQuotes WHERE AuthorId = a.AuthorId) AS c
OUTER APPLY (SELECT TOP(1) Text, CreatedAt
             FROM CqrsQuotes WHERE AuthorId = a.AuthorId
             ORDER BY CreatedAt DESC) AS l
WHERE a.AuthorId = @AuthorId";

    private readonly DbSettings _settings;

    public GetAuthorSummaryDapperHandler(DbSettings settings)
    {
        _settings = settings;
    }

    public async Task<AuthorSummaryView?> Handle(GetAuthorSummaryDapperQuery query, CancellationToken ct)
    {
        await using var conn = new SqlConnection(_settings.ConnectionString);
        var cmd = new CommandDefinition(
            query.Tuned ? TunedSql : SameAsEfSql,
            new { query.AuthorId },
            cancellationToken: ct);
        return await conn.QuerySingleOrDefaultAsync<AuthorSummaryView>(cmd);
    }
}