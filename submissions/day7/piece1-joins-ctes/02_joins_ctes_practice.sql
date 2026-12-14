USE QuotesDb;
GO

-- INNER JOIN: drops the author with no quotes
SELECT a.Name, COUNT(*) AS QuoteCount
FROM dbo.Authors a
INNER JOIN dbo.Quotes q ON q.AuthorId = a.AuthorId
GROUP BY a.Name;

-- LEFT JOIN: keeps the author with no quotes (count = 0)
SELECT a.Name, COUNT(q.QuoteId) AS QuoteCount
FROM dbo.Authors a
LEFT JOIN dbo.Quotes q ON q.AuthorId = a.AuthorId
GROUP BY a.Name;

-- CROSS JOIN: every author with every era label
SELECT a.Name, e.Era
FROM dbo.Authors a
CROSS JOIN (VALUES (N'classic'), (N'modern')) AS e(Era);

-- Non-recursive CTE
WITH PerAuthor AS (
    SELECT AuthorId, COUNT(*) AS Cnt FROM dbo.Quotes GROUP BY AuthorId
)
SELECT a.Name, p.Cnt
FROM dbo.Authors a JOIN PerAuthor p ON p.AuthorId = a.AuthorId;

-- Recursive CTE: numbers 1..10
WITH Numbers AS (
    SELECT 1 AS n
    UNION ALL
    SELECT n + 1 FROM Numbers WHERE n < 10
)
SELECT n FROM Numbers;

-- Recursive CTE, how many quotes were created on each of the last 7 days
WITH Days AS (
    SELECT CAST(SYSDATETIME() AS DATE) AS d
    UNION ALL
    SELECT DATEADD(DAY, -1, d) FROM Days
    WHERE d > DATEADD(DAY, -6, CAST(SYSDATETIME() AS DATE))
)
SELECT d.d, COUNT(q.QuoteId) AS QuotesThatDay
FROM Days d
LEFT JOIN dbo.Quotes q ON CAST(q.CreatedAt AS DATE) = d.d
GROUP BY d.d
ORDER BY d.d DESC;