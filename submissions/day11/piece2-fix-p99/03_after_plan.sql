USE QuotesDb;

SET STATISTICS IO ON;
GO

DECLARE @p INT = 500;
SELECT [q].[QuoteId], [q].[AuthorId], [q].[CreatedAt], [q].[Text]
FROM [PerfQuotes] AS [q]
WHERE [q].[AuthorId] = @p;
