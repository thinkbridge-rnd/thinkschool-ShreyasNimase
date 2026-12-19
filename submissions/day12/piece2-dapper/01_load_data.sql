USE QuotesDb;
GO
INSERT INTO dbo.CqrsAuthors (Name) VALUES (N'Load Test Author');
GO

DECLARE @id INT = (SELECT AuthorId FROM dbo.CqrsAuthors WHERE Name = N'Load Test Author');

WITH Numbers AS (
    SELECT 1 AS n
    UNION ALL
    SELECT n + 1 FROM Numbers WHERE n < 20000
)
INSERT INTO dbo.CqrsQuotes (AuthorId, Text, CreatedAt)
SELECT @id, CONCAT(N'Load quote ', n), DATEADD(MINUTE, -n, SYSUTCDATETIME())
FROM Numbers
OPTION (MAXRECURSION 0);

UPDATE STATISTICS dbo.CqrsQuotes;

SELECT @id AS LoadAuthorId,
       (SELECT COUNT(*) FROM dbo.CqrsQuotes WHERE AuthorId = @id) AS Quotes;
