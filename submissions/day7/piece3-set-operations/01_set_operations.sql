USE QuotesDb;
GO

-- Q1: authors who have quotes but no tags (EXCEPT)
WITH AuthorsWithQuotes AS (
    SELECT DISTINCT a.AuthorId, a.Name
    FROM dbo.Authors a
    INNER JOIN dbo.Quotes q ON q.AuthorId = a.AuthorId
),
AuthorsWithTags AS (
    SELECT DISTINCT a.AuthorId, a.Name
    FROM dbo.Authors a
    INNER JOIN dbo.Quotes q     ON q.AuthorId = a.AuthorId
    INNER JOIN dbo.QuoteTags qt ON qt.QuoteId = q.QuoteId
)
SELECT AuthorId, Name FROM AuthorsWithQuotes
EXCEPT
SELECT AuthorId, Name FROM AuthorsWithTags
ORDER BY Name;

GO

-- Q2: authors in both the classic and modern sets (INTERSECT)
WITH AuthorTags AS (
    SELECT a.AuthorId, a.Name, a.Era, t.Name AS TagName, t.Category
    FROM dbo.Authors a
    INNER JOIN dbo.Quotes q     ON q.AuthorId = a.AuthorId
    INNER JOIN dbo.QuoteTags qt ON qt.QuoteId = q.QuoteId
    INNER JOIN dbo.Tags t       ON t.TagId = qt.TagId
)
SELECT AuthorId, Name FROM AuthorTags WHERE Category = 'classic'
INTERSECT
SELECT AuthorId, Name FROM AuthorTags WHERE Category = 'modern'
ORDER BY Name;

GO

-- Q3: combined distinct tag list for classic-era and modern-era authors (UNION)
WITH AuthorTags AS (
    SELECT a.AuthorId, a.Name, a.Era, t.Name AS TagName, t.Category
    FROM dbo.Authors a
    INNER JOIN dbo.Quotes q     ON q.AuthorId = a.AuthorId
    INNER JOIN dbo.QuoteTags qt ON qt.QuoteId = q.QuoteId
    INNER JOIN dbo.Tags t       ON t.TagId = qt.TagId
)
SELECT TagName FROM AuthorTags WHERE Era = 'classic'
UNION
SELECT TagName FROM AuthorTags WHERE Era = 'modern'
ORDER BY TagName;