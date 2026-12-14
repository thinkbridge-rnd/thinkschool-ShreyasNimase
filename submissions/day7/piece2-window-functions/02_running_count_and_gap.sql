USE QuotesDb;
GO

SELECT
    a.Name,
    q.Text,
    q.CreatedAt,
    COUNT(*) OVER (PARTITION BY q.AuthorId
                   ORDER BY q.CreatedAt, q.QuoteId) AS RunningCount,
    DATEDIFF(DAY,
             LAG(q.CreatedAt) OVER (PARTITION BY q.AuthorId
                                    ORDER BY q.CreatedAt, q.QuoteId),
             q.CreatedAt) AS DaysSincePrevious
FROM dbo.Quotes q
INNER JOIN dbo.Authors a ON a.AuthorId = q.AuthorId
ORDER BY a.Name, q.CreatedAt;