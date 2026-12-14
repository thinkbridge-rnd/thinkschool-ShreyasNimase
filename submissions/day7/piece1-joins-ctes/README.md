# Day 7 piece1: Joins and CTEs

Practice schema (QuotesDb) modelled on the Quotes domain, created fresh on a local
SQL Server 2022 instance. Tables used here: Authors and Quotes.

## Query
```sql
USE QuotesDb;
GO

WITH QuoteSummary AS (
    SELECT
        AuthorId,
        COUNT(*)       AS QuoteCount,
        MAX(CreatedAt) AS LatestDate
    FROM dbo.Quotes
    GROUP BY AuthorId
)
SELECT
    a.AuthorId,
    a.Name,
    ISNULL(s.QuoteCount, 0) AS QuoteCount,
    q.Text                  AS LatestQuote,
    s.LatestDate            AS LatestQuoteDate
FROM dbo.Authors a
LEFT JOIN QuoteSummary s ON s.AuthorId = a.AuthorId
LEFT JOIN dbo.Quotes q   ON q.AuthorId = s.AuthorId
                        AND q.CreatedAt = s.LatestDate
ORDER BY QuoteCount DESC, a.Name;
```

## Result (top 10 rows)

| AuthorId | Name | QuoteCount | LatestQuote | LatestQuoteDate |
| :--- | :--- | ---: | :--- | :--- |
| 1 | Mark Twain | 3 | Courage is resistance to fear, mastery of fear, not absence of fear. | 2026-11-20 00:00:00.0000000 |
| 5 | Maya Angelou | 3 | We delight in the beauty of the butterfly, but rarely admit the changes it has gone through. | 2026-12-12 00:00:00.0000000 |
| 3 | Oscar Wilde | 3 | I can resist everything except temptation. | 2026-12-10 00:00:00.0000000 |
| 4 | Aristotle | 2 | Knowing yourself is the beginning of all wisdom. | 2026-09-14 00:00:00.0000000 |
| 7 | Brene Brown | 2 | Vulnerability is not weakness. | 2026-12-13 00:00:00.0000000 |
| 2 | Jane Austen | 2 | A large income is the best recipe for happiness I ever heard of. | 2026-06-18 00:00:00.0000000 |
| 9 | Seneca | 2 | Luck is what happens when preparation meets opportunity. | 2026-11-03 00:00:00.0000000 |
| 6 | Steve Jobs | 2 | Your time is limited, so do not waste it living someone else's life. | 2026-10-05 00:00:00.0000000 |
| 8 | Haruki Murakami | 1 | Pain is inevitable. Suffering is optional. | 2026-05-27 00:00:00.0000000 |
| 10 | Toni Morrison | 0 | NULL | NULL |

## Why a CTE over a correlated subquery?
The CTE works out each author's quote count and latest date once, and I join to it,
instead of re-running a subquery for every author row. It is also easier to read.

## What I learned
- An INNER JOIN drops authors with no quotes (9 rows), but a LEFT JOIN keeps them (10 rows).
  That is why Toni Morrison still shows up with a count of 0.
- A CTE lets me give a step a name (QuoteSummary) and then use it like a table, so the
  main query stays short and readable.
- A recursive CTE has a starting row, a UNION ALL part that calls itself, and a condition
  that stops it.
- ISNULL turns the missing count for an author with no quotes into 0.

## What would break this
- If an author had two quotes with exactly the same CreatedAt, the second LEFT JOIN would
  match both and that author would show up twice. A tiebreaker would be needed.
- On a large table this would be slow without an index on Quotes(AuthorId, CreatedAt),
  because it has to group and then look the quotes up again.
- If CreatedAt were NULL for some quotes, MAX would ignore them and the latest quote
  could be wrong.

## Files
- 00_setup.sql, 01_seed.sql: schema and data
- 02_joins_ctes_practice.sql: inner, left and cross joins, plain and recursive CTEs
- 03_author_latest_quote.sql: the graded query