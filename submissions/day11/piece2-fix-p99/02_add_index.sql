USE QuotesDb;
GO


CREATE NONCLUSTERED INDEX IX_PerfQuotes_AuthorId
    ON dbo.PerfQuotes (AuthorId)
    INCLUDE (CreatedAt, Text);
GO
SELECT name FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.PerfQuotes');
