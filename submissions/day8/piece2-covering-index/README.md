# Day 8 piece2: Covering index with INCLUDE

Table: dbo.QuotesBig in QuotesDb (100,000 rows). Measured with SET STATISTICS IO ON and
the actual execution plan in SSMS.

## Query
```sql
SELECT QuoteId, AuthorId, Text
FROM dbo.QuotesBig
WHERE AuthorId = 500;
```

## Before: plan with a Key Lookup
IX_QuotesBig_AuthorId finds the 100 matching rows, but it does not contain Text, so SQL
Server does a Key Lookup into the clustered index for each row.

![before](before_key_lookup.png)

```
  |--Nested Loops(Inner Join, OUTER REFERENCES:([Uniq1001], [QuotesDb].[dbo].[QuotesBig].[QuoteId], [Expr1004]) WITH UNORDERED PREFETCH)
       |--Index Seek(OBJECT:([QuotesDb].[dbo].[QuotesBig].[IX_QuotesBig_AuthorId]), SEEK:([QuotesDb].[dbo].[QuotesBig].[AuthorId]=(500)) ORDERED FORWARD)
       |--Clustered Index Seek(OBJECT:([QuotesDb].[dbo].[QuotesBig].[CIX_QuotesBig_QuoteId]), SEEK:([QuotesDb].[dbo].[QuotesBig].[QuoteId]=[QuotesDb].[dbo].[QuotesBig].[QuoteId] AND [Uniq1001]=[Uniq1001]) LOOKUP ORDERED FORWARD)
```
Logical reads: 518

## The covering index
```sql
CREATE NONCLUSTERED INDEX IX_QuotesBig_AuthorId_Covering
    ON dbo.QuotesBig (AuthorId)
    INCLUDE (Text);
```

## After: Key Lookup gone
The new index holds AuthorId, QuoteId and Text, so the query is answered from the index
alone.

![after](after_covering_index.png)

```
  |--Index Seek(OBJECT:([QuotesDb].[dbo].[QuotesBig].[IX_QuotesBig_AuthorId_Covering]), SEEK:([QuotesDb].[dbo].[QuotesBig].[AuthorId]=CONVERT_IMPLICIT(int,[@1],0)) ORDERED FORWARD)
```
Logical reads: 5

(The `[@1]` is there because SQL Server automatically turned the value 500 into a parameter.)

## Logical reads delta
| | Logical reads |
|---|---|
| Before (Index Seek + Key Lookup) | 518 |
| After (Index Seek only) | 5 |
| Reduction | 513 fewer reads (about 104x) |

## What I learned
- A Key Lookup is an extra trip to the clustered index for each row the index found,
  so it gets expensive as the number of rows grows (about 100 lookups here).
- INCLUDE adds columns to the index without sorting by them, so the query is covered
  and the lookup disappears.

## What would break this
- If the query asks for a column that is not in the index (for example CreatedAt), the
  Key Lookup comes back.
- Included columns make the index bigger and make inserts and updates slower, so I should
  not include every column.

## Files
- 01_covering_index.sql: the steps
- before_key_lookup.png, after_covering_index.png
- before_plan_key_lookup.csv, after_plan_covering_index.csv