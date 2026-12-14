# Day 7 piece3: Set operations

Uses the same practice schema (QuotesDb) as piece1 and piece2, created on a local
SQL Server 2022 instance. Tables used: Authors, Quotes, Tags, QuoteTags.

## Queries
```sql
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
```

## Results

**Q1: authors with quotes but no tags (2 rows)**

| AuthorId | Name |
| ---: | :--- |
| 8 | Haruki Murakami |
| 9 | Seneca |

**Q2: authors in both the classic and modern sets (3 rows)**

| AuthorId | Name |
| ---: | :--- |
| 1 | Mark Twain |
| 5 | Maya Angelou |
| 6 | Steve Jobs |

**Q3: combined distinct tag list (6 rows)**

| TagName |
| :--- |
| courage |
| humor |
| innovation |
| life |
| reflection |
| wisdom |

## Which operator and why
- **Q1 EXCEPT:** I take all authors who have quotes and remove the ones who have tagged
  quotes. What is left are authors with quotes but no tags.
- **Q2 INTERSECT:** I want only authors who appear in both the classic-tag list and the
  modern-tag list. I used tag categories because each author has only one Era, so an
  INTERSECT on Era would return no rows.
- **Q3 UNION:** I merge the tag lists of classic-era and modern-era authors. UNION removes
  duplicates, so a tag used by both groups (like "life") appears once. UNION ALL would
  return 17 rows instead of 6.

## What I learned
- EXCEPT, INTERSECT and UNION combine whole result sets, and each one removes duplicate
  rows. Only UNION ALL keeps duplicates.
- Both queries must return the same number of columns with compatible types, and ORDER BY
  goes only once, at the end.
- To pick the operator I ask: do I want rows in A but not B (EXCEPT), in both (INTERSECT),
  or in either (UNION)?
- A CTE can name a repeated join so each side of a set operation stays short, and the set
  operator still does the combining.

## What would break this
- If the two queries had a different number of columns or incompatible types, SQL Server
  would give an error.
- Q2 depends on how I define "classic" and "modern". Using Authors.Era would return no
  rows, since each author has one era.
- A CTE only lasts for the one statement after it, so each question needs its own WITH
  (and GO between them), otherwise SQL Server reports an invalid object name.
- If the same tag name existed in two categories, UNION would merge them into one row,
  which could hide a difference.

## Other files
- 01_set_operations.sql: the three queries