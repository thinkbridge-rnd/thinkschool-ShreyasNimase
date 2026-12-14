CREATE DATABASE QuotesDb;
GO
USE QuotesDb;
GO

CREATE TABLE dbo.Authors (
    AuthorId INT IDENTITY(1,1) PRIMARY KEY,
    Name     NVARCHAR(100) NOT NULL,
    Era      NVARCHAR(20)  NOT NULL
);

CREATE TABLE dbo.Quotes (
    QuoteId   INT IDENTITY(1,1) PRIMARY KEY,
    AuthorId  INT NOT NULL REFERENCES dbo.Authors(AuthorId),
    Text      NVARCHAR(500) NOT NULL,
    CreatedAt DATETIME2 NOT NULL
);

CREATE TABLE dbo.Tags (
    TagId    INT IDENTITY(1,1) PRIMARY KEY,
    Name     NVARCHAR(50) NOT NULL UNIQUE,
    Category NVARCHAR(50) NOT NULL
);

CREATE TABLE dbo.QuoteTags (
    QuoteId INT NOT NULL REFERENCES dbo.Quotes(QuoteId),
    TagId   INT NOT NULL REFERENCES dbo.Tags(TagId),
    PRIMARY KEY (QuoteId, TagId)
);