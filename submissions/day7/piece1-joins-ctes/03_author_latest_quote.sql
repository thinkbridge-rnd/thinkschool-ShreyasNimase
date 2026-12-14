USE QuotesDb;
GO

WITH QuoteSummary AS (
    SELECT
        AuthorId,
        COUNT(*)       AS QuoteCount,
        MAX(CreatedAt) AS LatestDate
    FROM dbo.Quotes
    GROUP BY AuthorId
)
SELECT
    a.AuthorId,
    a.Name,
    ISNULL(s.QuoteCount, 0) AS QuoteCount,
    q.Text                  AS LatestQuote,
    s.LatestDate            AS LatestQuoteDate
FROM dbo.Authors a
LEFT JOIN QuoteSummary s ON s.AuthorId = a.AuthorId
LEFT JOIN dbo.Quotes q   ON q.AuthorId = s.AuthorId
                        AND q.CreatedAt = s.LatestDate
ORDER BY QuoteCount DESC, a.Name;