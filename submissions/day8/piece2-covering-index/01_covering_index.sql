USE QuotesDb;
GO
SET STATISTICS IO ON;
GO

-- BEFORE: index IX_QuotesBig_AuthorId does not contain Text, so there is a Key Lookup
SELECT QuoteId, AuthorId, Text
FROM dbo.QuotesBig
WHERE AuthorId = 500;
GO

-- Covering index: Text is stored in the index with INCLUDE
CREATE NONCLUSTERED INDEX IX_QuotesBig_AuthorId_Covering
    ON dbo.QuotesBig (AuthorId)
    INCLUDE (Text);
GO

-- AFTER: same query, answered from the index alone
SELECT QuoteId, AuthorId, Text
FROM dbo.QuotesBig
WHERE AuthorId = 500;
GO