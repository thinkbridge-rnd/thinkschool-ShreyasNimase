# Day 11 piece2: Drop p99 by 10x

Fixes the standalone SlowApi from piece1 (same endpoint URL, same k6 command and load).
The main Quotes API is not touched.

## Changes
1. N+1 removed: the endpoint runs ONE query instead of 1 + 100.
2. Index added on PerfQuotes (AuthorId).

```csharp
app.MapGet("/api/perf/authors-slow", async (int? take, PerfDbContext db, CancellationToken ct) =>
{
    var count = Math.Clamp(take ?? 100, 1, 1000);

    var result = await db.Authors
        .OrderBy(a => a.AuthorId)
        .Take(count)
        .Select(a => new AuthorSummary(
            a.AuthorId,
            a.Name,
            db.Quotes.Count(q => q.AuthorId == a.AuthorId),
            db.Quotes
                .Where(q => q.AuthorId == a.AuthorId)
                .OrderByDescending(q => q.CreatedAt)
                .Select(q => q.Text)
                .FirstOrDefault()))
        .ToListAsync(ct);

    return Results.Ok(result);
});
```

```sql
CREATE NONCLUSTERED INDEX IX_PerfQuotes_AuthorId
    ON dbo.PerfQuotes (AuthorId)
    INCLUDE (CreatedAt, Text);
```

## SQL after (one statement, captured from EF)
```sql
SELECT TOP(@p) [p].[AuthorId], [p].[Name], (
    SELECT COUNT(*)
    FROM [PerfQuotes] AS [p0]
    WHERE [p0].[AuthorId] = [p].[AuthorId]), (
    SELECT TOP(1) [p1].[Text]
    FROM [PerfQuotes] AS [p1]
    WHERE [p1].[AuthorId] = [p].[AuthorId]
    ORDER BY [p1].[CreatedAt] DESC)
FROM [PerfAuthors] AS [p]
ORDER BY [p].[AuthorId]
```
SQL queries per request (take=100): before 101, after 1.

## Results (k6, 10 virtual users, 30 seconds, take=100, Release build, identical command)
| | p50 | p99 | req/s | Requests in 30 s | Errors |
|---|---|---|---|---|---|
| Before (N+1, no index) | 17.04 s | 19.87 s | 0.58 | 20 | 0% |
| N+1 fixed only | 12.07 s | 16.15 s | 0.79 | 31 | 0% |
| After (fix + index) | 101.17 ms | 439.36 ms | 80.85 | 2,431 | 0% |

**p99 improvement: 19.87 s to 439 ms, about 45x faster (target was 10x or more).**
p50 improved about 168x and throughput about 139x.

Removing the N+1 alone improved p99 only about 1.2x, because the single query still
scanned the table. The index gave the rest. One separate single curl of the no-index
version also hit the 30 s SQL command timeout (see after_noindex_timeout.txt); the k6 run
of the same code completed normally.

![after k6](after_k6.png)

## Execution plans

**Before** (per-author query, AuthorId = 500): Clustered Index Scan on PerfQuotes,
983 logical reads per author (about 98,300 per request).
```
|--Clustered Index Scan(OBJECT:([QuotesDb].[dbo].[PerfQuotes].[PK__PerfQuot__AF9688C1F5E31EFF] AS [q]), WHERE:([QuotesDb].[dbo].[PerfQuotes].[AuthorId] as [q].[AuthorId]=[@p]))
```
![before](../piece1-profile-slow-endpoint/plan_clustered_scan.png)

**After** (per-author query): Index Seek on IX_PerfQuotes_AuthorId, 5 logical reads
(983 down to 5).
```
|--Index Seek(OBJECT:([QuotesDb].[dbo].[PerfQuotes].[IX_PerfQuotes_AuthorId] AS [q]), SEEK:([q].[AuthorId]=[@p]) ORDERED FORWARD)
```
![after](plan_after_index_seek.png)

**After** (the real endpoint query for 100 authors): one Index Seek (NonClustered) on
IX_PerfQuotes_AuthorId (10,000 rows read), no Clustered Index Scan on PerfQuotes (the only
scan is on the small PerfAuthors table), 593 logical reads in total for all 100 authors,
about 0.05 s. The remaining cost is a Top N Sort for the latest quote per author.
The full plan is in plan_after_endpoint_query.sqlplan.

![endpoint plan](plan_after_endpoint_query.png)

## What I learned
- Two separate problems needed two separate fixes. Removing the N+1 cut 101 queries to 1
  but barely helped p99, and the index on AuthorId did the real work.
- Measuring after each fix with the identical k6 load showed which fix mattered.
- Logical reads for one author fell from 983 to 5, and for a whole request from about
  98,300 to 593.

## What would break this
- The index slows inserts and updates on PerfQuotes and uses extra storage.
- The single query is only fast while the index exists. If it is dropped or the data grows
  a lot, the scans come back, so the load test should be rerun regularly.
- The latest-quote sub-select still needs a sort. An index on (AuthorId, CreatedAt DESC)
  would remove it, but it was not needed because the 10x target was already met.

## Files
- SlowApi/Program.cs: fixed endpoint
- 02_add_index.sql, 03_after_plan.sql: index and plan query
- loadtest.js: same load test as piece1
- after_noindex_k6.txt, after_noindex_timeout.txt: N+1 fixed without index
- after_k6.txt, after_k6.png: final run
- after_sql.txt: the single SQL statement
- plan_after_text.txt, plan_after_index_seek.png, plan_after_endpoint_query.png,
  plan_after_endpoint_query.sqlplan: plans after the fix