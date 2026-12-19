USE QuotesDb;
GO

DROP TABLE IF EXISTS dbo.CqrsQuotes;
DROP TABLE IF EXISTS dbo.CqrsAuthors;
GO

CREATE TABLE dbo.CqrsAuthors (
    AuthorId INT IDENTITY(1,1) PRIMARY KEY,
    Name     NVARCHAR(100) NOT NULL
);

CREATE TABLE dbo.CqrsQuotes (
    QuoteId   INT IDENTITY(1,1) PRIMARY KEY,
    AuthorId  INT NOT NULL REFERENCES dbo.CqrsAuthors(AuthorId),
    Text      NVARCHAR(1000) NOT NULL,
    CreatedAt DATETIME2 NOT NULL
);

CREATE NONCLUSTERED INDEX IX_CqrsQuotes_AuthorId
    ON dbo.CqrsQuotes (AuthorId) INCLUDE (CreatedAt, Text);
GO

INSERT INTO dbo.CqrsAuthors (Name) VALUES (N'Mark Twain');
INSERT INTO dbo.CqrsAuthors (Name) VALUES (N'Maya Angelou');
INSERT INTO dbo.CqrsAuthors (Name) VALUES (N'Seneca ');
GO

INSERT INTO dbo.CqrsQuotes (AuthorId, Text, CreatedAt) VALUES
(1, N'The secret of getting ahead is getting started.', '2026-01-15'),
(1, N'Kindness is the language which the deaf can hear and the blind can see.', '2026-03-02'),
(2, N'Nothing will work unless you do.', '2026-02-22');
GO

SELECT (SELECT COUNT(*) FROM dbo.CqrsAuthors) AS Authors,
       (SELECT COUNT(*) FROM dbo.CqrsQuotes)  AS Quotes;   -- 3 and 3

