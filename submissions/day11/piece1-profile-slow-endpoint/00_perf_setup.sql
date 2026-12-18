USE QuotesDb;
GO

DROP TABLE IF EXISTS dbo.PerfQuotes;
DROP TABLE IF EXISTS dbo.PerfAuthors;
GO

CREATE TABLE dbo.PerfAuthors (
    AuthorId INT NOT NULL PRIMARY KEY,
    Name     NVARCHAR(100) NOT NULL
);
CREATE TABLE dbo.PerfQuotes (
    QuoteId   INT NOT NULL PRIMARY KEY,
    AuthorId  INT NOT NULL,
    Text      NVARCHAR(200) NOT NULL,
    CreatedAt DATETIME2 NOT NULL
);
GO

WITH Numbers AS (
    SELECT 1 AS n UNION ALL SELECT n + 1 FROM Numbers WHERE n < 1000
)
INSERT INTO dbo.PerfAuthors (AuthorId, Name)
SELECT n, CONCAT(N'Author ', n) FROM Numbers
OPTION (MAXRECURSION 0);
GO

WITH Numbers AS (
    SELECT 1 AS n UNION ALL SELECT n + 1 FROM Numbers WHERE n < 100000
)
INSERT INTO dbo.PerfQuotes (QuoteId, AuthorId, Text, CreatedAt)
SELECT n, (n % 1000) + 1, CONCAT(N'Sample quote number ', n),
       DATEADD(MINUTE, -n * 5, '2026-12-15')
FROM Numbers
OPTION (MAXRECURSION 0);
GO

SELECT (SELECT COUNT(*) FROM dbo.PerfAuthors) AS Authors,
       (SELECT COUNT(*) FROM dbo.PerfQuotes)  AS Quotes;