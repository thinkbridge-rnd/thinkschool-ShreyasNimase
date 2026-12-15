# Day 8 piece1: Clustered vs non-clustered indexes

Table: dbo.QuotesBig in QuotesDb, with 100,000 generated rows (SELECT COUNT(*) = 100000).
It started with no index at all. Measured with SET STATISTICS IO ON and the actual
execution plan in SSMS.

## Index DDL
```sql
CREATE CLUSTERED INDEX CIX_QuotesBig_QuoteId ON dbo.QuotesBig (QuoteId);
CREATE NONCLUSTERED INDEX IX_QuotesBig_AuthorId ON dbo.QuotesBig (AuthorId);
CREATE NONCLUSTERED INDEX IX_QuotesBig_CreatedAt ON dbo.QuotesBig (CreatedAt);
```

## Query that uses each index and logical reads

| # | Query | Index used | Before (no index) | After |
|---|---|---|---|---|
| 1 | SELECT * FROM dbo.QuotesBig WHERE QuoteId = 50000; | CIX_QuotesBig_QuoteId | 978 reads (Table Scan) | 3 reads (Clustered Index Seek) |
| 2 | SELECT QuoteId, AuthorId FROM dbo.QuotesBig WHERE AuthorId = 500; | IX_QuotesBig_AuthorId | 978 reads (Table Scan) | 2 reads (Index Seek) |
| 3 | SELECT QuoteId, CreatedAt FROM dbo.QuotesBig WHERE CreatedAt >= '2026-12-14' AND CreatedAt < '2026-12-15'; | IX_QuotesBig_CreatedAt | 978 reads (Table Scan) | 2 reads (Index Seek) |


## Write-side cost
Inserting the same 5 rows took 15 logical reads on QuotesBig with only the clustered
index and 40 logical reads with all three indexes, because every insert also has to
update each non-clustered index.

## What I learned
- Without an index SQL Server reads the whole table (978 logical reads). A clustered or
  non-clustered index lets it seek straight to the rows, which cut the reads to 2 or 3.
- A non-clustered index is a separate sorted list of one column, so queries that filter
  on that column can seek instead of scan.
- Indexes make reads faster but writes slower. The same 5-row insert went from 15 to 40
  reads once there were three indexes.

## What would break this
- An index on a column that queries never filter on is never used, but it still slows
  every insert.
- If a query returns most of the table, SQL Server may scan anyway, so the index would
  not help.

## Files
- 00_create_and_load.sql: creates the table and loads 100,000 rows
- 01_index_experiment.sql: the steps, run in order