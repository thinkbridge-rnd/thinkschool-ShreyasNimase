USE QuotesDb;
GO

-- ROW_NUMBER: number each author's quotes from oldest to newest
SELECT a.Name, q.CreatedAt,
       ROW_NUMBER() OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.QuoteId) AS RowNum
FROM dbo.Quotes q
INNER JOIN dbo.Authors a ON a.AuthorId = q.AuthorId
ORDER BY a.Name, q.CreatedAt;

-- LAG and LEAD: the previous and next quote date for the same author
SELECT a.Name, q.CreatedAt,
       LAG(q.CreatedAt)  OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.QuoteId) AS PreviousDate,
       LEAD(q.CreatedAt) OVER (PARTITION BY q.AuthorId ORDER BY q.CreatedAt, q.QuoteId) AS NextDate
FROM dbo.Quotes q
INNER JOIN dbo.Authors a ON a.AuthorId = q.AuthorId
ORDER BY a.Name, q.CreatedAt;

-- RANK: rank authors by how many quotes they have (ties share a rank)
WITH QuoteCounts AS (
    SELECT AuthorId, COUNT(*) AS QuoteCount
    FROM dbo.Quotes
    GROUP BY AuthorId
)
SELECT a.Name, qc.QuoteCount,
       RANK() OVER (ORDER BY qc.QuoteCount DESC) AS QuoteRank
FROM QuoteCounts qc
INNER JOIN dbo.Authors a ON a.AuthorId = qc.AuthorId
ORDER BY QuoteRank, a.Name;

-- Running total: add up the quote counts one author at a time
WITH QuoteCounts AS (
    SELECT AuthorId, COUNT(*) AS QuoteCount
    FROM dbo.Quotes
    GROUP BY AuthorId
)
SELECT a.Name, qc.QuoteCount,
       SUM(qc.QuoteCount) OVER (ORDER BY qc.QuoteCount DESC, a.Name
                                ROWS UNBOUNDED PRECEDING) AS RunningTotal
FROM QuoteCounts qc
INNER JOIN dbo.Authors a ON a.AuthorId = qc.AuthorId
ORDER BY qc.QuoteCount DESC, a.Name;