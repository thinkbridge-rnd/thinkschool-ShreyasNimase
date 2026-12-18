# Day 11 piece1: Profile a slow endpoint

The Week-1 Quote stores the author as text, so the demo uses its own PerfAuthors and
PerfQuotes tables and sits in a standalone API (SlowApi). This keeps the main API's model,
migrations, tests and deployment unchanged.

- Endpoint: GET /api/perf/authors-slow?take=100
- Data: dbo.PerfAuthors (1,000 rows) and dbo.PerfQuotes (100,000 rows) in QuotesDb
- Code: SlowApi/Program.cs (.NET 10, EF Core 10, SQL Server)

## What makes it slow
1. N+1: one query loads the authors, then one more query runs per author.
2. No index on PerfQuotes.AuthorId, so every per-author query scans the whole table.

## Baseline (k6, 10 virtual users, 30 seconds, Release build)
| Metric | Value |
|---|---|
| p50 | 17.04 s |
| p99 | 19.87 s |
| avg | 16.97 s |
| Requests per second | 0.58 |
| Errors | 0.00% |
| Checks passed | 100% (20 of 20) |
| SQL queries per request (take=100) | 101 |

Only 20 requests completed in the run, so p99 is close to the maximum (20.14 s).

Command (piece2 reuses it exactly):
```
k6 run -e BASE_URL=http://localhost:5080 --summary-trend-stats="avg,min,med,p(90),p(95),p(99),max" loadtest.js
```

![k6 baseline](baseline_k6.png)

## SQL it emits
Captured with EF Core LogTo for one request with take=3. It logged 4 statements:

```sql
-- Query 1 (runs once): load the authors
SELECT TOP(@p) [p].[AuthorId], [p].[Name]
FROM [PerfAuthors] AS [p]
ORDER BY [p].[AuthorId]

-- Queries 2, 3, 4 (one per author): same statement each time
SELECT [p].[QuoteId], [p].[AuthorId], [p].[CreatedAt], [p].[Text]
FROM [PerfQuotes] AS [p]
WHERE [p].[AuthorId] = @author_AuthorId
```

Pattern: 1 query for the authors plus 1 query per author is N+1. With take=100 one
request runs 1 + 100 = 101 queries. The full log is in offending_sql.txt.

## Execution plan
SSMS actual plan of the per-author query (AuthorId = 500):

```
|--Clustered Index Scan(OBJECT:([QuotesDb].[dbo].[PerfQuotes].[PK__PerfQuot__AF9688C1F5E31EFF] AS [q]), WHERE:([QuotesDb].[dbo].[PerfQuotes].[AuthorId] as [q].[AuthorId]=[@p]))
```

Logical reads: 983 for ONE author (100 rows returned).
983 reads x 100 authors = about 98,300 logical reads per request.

![plan](plan_clustered_scan.png)

## The two biggest problems
1. N+1 queries: one request sends 101 queries to the database instead of 1 or 2, so
   round trips dominate the response time.
2. Missing index on PerfQuotes.AuthorId: the plan is a Clustered Index Scan, so every one
   of those queries reads the whole 100,000-row table (983 reads) to return about 100 rows.

## What I learned
- An endpoint can return the right data and still be very slow: one request sent 101
  queries, and each one scanned the whole table.
- k6 (p50/p99), the EF SQL log and the execution plan together show where the time goes,
  so the fix in piece2 can be measured instead of guessed.

## What would break this
- It gets worse as data grows: more authors means more queries per request, and a bigger
  table means each scan reads more pages.
- Under heavier load the database becomes the bottleneck, and p99 climbs much faster than p50.

## Files
- 00_perf_setup.sql: demo tables and data
- 01_offending_query_plan.sql: the query used for the plan
- SlowApi/: the standalone API
- loadtest.js, baseline_k6.txt, baseline_k6.png: load test and result
- offending_sql.txt, plan_text.txt, plan_clustered_scan.png: SQL and plan evidence