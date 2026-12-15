USE QuotesDb;
GO

CREATE TABLE dbo.QuotesBig (
    QuoteId   INT           NOT NULL,
    AuthorId  INT           NOT NULL,
    Text      NVARCHAR(200) NOT NULL,
    CreatedAt DATETIME2     NOT NULL
);
GO


WITH Numbers AS (
    SELECT 1 AS n
    UNION ALL
    SELECT n + 1 FROM Numbers WHERE n < 100000
)
INSERT INTO dbo.QuotesBig (QuoteId, AuthorId, Text, CreatedAt)
SELECT
    n,
    (n % 1000) + 1,
    CONCAT(N'Sample quote number ', n),
    DATEADD(MINUTE, -n * 5, '2026-12-15')
FROM Numbers
OPTION (MAXRECURSION 0);
GO

SELECT COUNT(*) AS TotalRows FROM dbo.QuotesBig;
