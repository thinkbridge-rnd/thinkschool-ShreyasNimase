# Day 7 piece2: Window functions

Uses the same practice schema (QuotesDb) as piece1. Tables used: Authors and Quotes.

## Query
```sql
USE QuotesDb;
GO

SELECT
    a.Name,
    q.Text,
    q.CreatedAt,
    COUNT(*) OVER (PARTITION BY q.AuthorId
                   ORDER BY q.CreatedAt, q.QuoteId) AS RunningCount,
    DATEDIFF(DAY,
             LAG(q.CreatedAt) OVER (PARTITION BY q.AuthorId
                                    ORDER BY q.CreatedAt, q.QuoteId),
             q.CreatedAt) AS DaysSincePrevious
FROM dbo.Quotes q
INNER JOIN dbo.Authors a ON a.AuthorId = q.AuthorId
ORDER BY a.Name, q.CreatedAt;
```

## Sample rows
| Name | Text | CreatedAt | RunningCount | DaysSincePrevious |
| :--- | :--- | :--- | ---: | ---: |
| Aristotle | We are what we repeatedly do. | 2026-04-04 00:00:00.0000000 | 1 | NULL |
| Aristotle | Knowing yourself is the beginning of all wisdom. | 2026-09-14 00:00:00.0000000 | 2 | 163 |
| Brene Brown | Courage starts with showing up and letting ourselves be seen. | 2026-08-21 00:00:00.0000000 | 1 | NULL |
| Brene Brown | Vulnerability is not weakness. | 2026-12-13 00:00:00.0000000 | 2 | 114 |
| Haruki Murakami | Pain is inevitable. Suffering is optional. | 2026-05-27 00:00:00.0000000 | 1 | NULL |
| Jane Austen | There is no charm equal to tenderness of heart. | 2026-02-10 00:00:00.0000000 | 1 | NULL |
| Jane Austen | A large income is the best recipe for happiness I ever heard of. | 2026-06-18 00:00:00.0000000 | 2 | 128 |
| Mark Twain | The secret of getting ahead is getting started. | 2026-01-15 00:00:00.0000000 | 1 | NULL |
| Mark Twain | Kindness is the language which the deaf can hear and the blind can see. | 2026-03-02 00:00:00.0000000 | 2 | 46 |
| Mark Twain | Courage is resistance to fear, mastery of fear, not absence of fear. | 2026-11-20 00:00:00.0000000 | 3 | 263 |
| Maya Angelou | Nothing will work unless you do. | 2026-02-22 00:00:00.0000000 | 1 | NULL |
| Maya Angelou | Try to be a rainbow in someone's cloud. | 2026-07-30 00:00:00.0000000 | 2 | 158 |
| Maya Angelou | We delight in the beauty of the butterfly, but rarely admit the changes it has gone through. | 2026-12-12 00:00:00.0000000 | 3 | 135 |
| Oscar Wilde | Be yourself; everyone else is already taken. | 2026-01-28 00:00:00.0000000 | 1 | NULL |
| Oscar Wilde | We are all in the gutter, but some of us are looking at the stars. | 2026-05-09 00:00:00.0000000 | 2 | 101 |
| Oscar Wilde | I can resist everything except temptation. | 2026-12-10 00:00:00.0000000 | 3 | 215 |
| Seneca | We suffer more often in imagination than in reality. | 2026-06-06 00:00:00.0000000 | 1 | NULL |
| Seneca | Luck is what happens when preparation meets opportunity. | 2026-11-03 00:00:00.0000000 | 2 | 150 |
| Steve Jobs | Stay hungry, stay foolish. | 2026-03-17 00:00:00.0000000 | 1 | NULL |
| Steve Jobs | Your time is limited, so do not waste it living someone else's life. | 2026-10-05 00:00:00.0000000 | 2 | 202 |

## How it works
- COUNT(*) OVER (PARTITION BY AuthorId ORDER BY CreatedAt, QuoteId) gives a running count per author.
- LAG(CreatedAt) gets the previous quote date for the same author, and DATEDIFF(DAY, ...) gives the gap in days.
- The first quote of each author has no previous quote, so the gap is NULL.

## What I learned
- A window function with OVER (...) adds a calculated column but keeps every row. GROUP BY squeezes rows into one per group, so it can't show each quote and its running count together.
- PARTITION BY AuthorId restarts the calculation for each author, so the running count goes 1, 2, 3 per author.
- LAG reads the previous row, so I can find the gap in days since the last quote without a self join. An author's first quote has no previous one, so its gap is NULL.
- RANK gives tied authors the same number and then skips (1, 1, 1, 4...), while ROW_NUMBER always gives a different number to each row.

## What would break this
- If two quotes by the same author had the same CreatedAt, the order would be unclear and the running count and gap could change between runs. I added QuoteId as a tiebreaker to prevent this.
- If CreatedAt were NULL for some quotes, the gap for that row and the next one would be NULL, so the results would be misleading.
- On a large table this would be slow without an index on Quotes(AuthorId, CreatedAt), because SQL Server has to sort every author's rows to build each window.

## Other files
- 01_window_practice.sql: ROW_NUMBER, LAG/LEAD, RANK and a running total with SUM() OVER
- 02_running_count_and_gap.sql: the graded query