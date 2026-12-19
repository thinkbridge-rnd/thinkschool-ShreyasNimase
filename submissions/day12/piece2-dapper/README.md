# Day 12 piece2: When to reach for Dapper

Standalone project (a copy of piece1's CqrsApi: .NET 10, EF Core 10, Dapper 2, MediatR 12).
It compares three implementations of GetAuthorSummaryQuery. The main Quotes API is not
touched. The tables come from ../piece1-cqrs-lite/00_cqrs_setup.sql.

## Variants
- **A. EF Core**: the piece1 handler (AsNoTracking projection).
- **B. Dapper, same SQL as EF**: the SQL EF generated, run through Dapper. This isolates the pure ORM overhead.
- **C. Dapper, hand-tuned SQL**: OUTER APPLY finds the latest quote's text and date together.

## Data
- Load author (id 5): 20,000 quotes, added by 01_load_data.sql.
- Small author (id 1): 2 quotes.

## Implementations

**A. EF Core**
```csharp
var view = await _db.Authors.AsNoTracking()
    .Where(a => a.AuthorId == query.AuthorId)
    .Select(a => new AuthorSummaryView(
        a.AuthorId, a.Name, a.Quotes.Count(),
        a.Quotes.OrderByDescending(q => q.CreatedAt).Select(q => q.Text).FirstOrDefault(),
        a.Quotes.OrderByDescending(q => q.CreatedAt).Select(q => (DateTime?)q.CreatedAt).FirstOrDefault()))
    .FirstOrDefaultAsync(ct);
```

**B. Dapper, same SQL as EF**
```csharp
const string sql = @"
SELECT TOP(1) c.AuthorId, c.Name, (
    SELECT COUNT(*) FROM CqrsQuotes AS c0 WHERE c.AuthorId = c0.AuthorId) AS QuoteCount, (
    SELECT TOP(1) c1.Text FROM CqrsQuotes AS c1
    WHERE c.AuthorId = c1.AuthorId ORDER BY c1.CreatedAt DESC) AS LatestQuote, (
    SELECT TOP(1) c2.CreatedAt FROM CqrsQuotes AS c2
    WHERE c.AuthorId = c2.AuthorId ORDER BY c2.CreatedAt DESC) AS LatestQuoteAt
FROM CqrsAuthors AS c
WHERE c.AuthorId = @AuthorId";
var view = await conn.QuerySingleOrDefaultAsync<AuthorSummaryView>(
    new CommandDefinition(sql, new { query.AuthorId }, cancellationToken: ct));
```

**C. Dapper, hand-tuned SQL**
```sql
SELECT a.AuthorId, a.Name, c.QuoteCount, l.Text AS LatestQuote, l.CreatedAt AS LatestQuoteAt
FROM CqrsAuthors AS a
OUTER APPLY (SELECT COUNT(*) AS QuoteCount FROM CqrsQuotes WHERE AuthorId = a.AuthorId) AS c
OUTER APPLY (SELECT TOP(1) Text, CreatedAt FROM CqrsQuotes
             WHERE AuthorId = a.AuthorId ORDER BY CreatedAt DESC) AS l
WHERE a.AuthorId = @AuthorId
```

All three returned identical JSON for authors 1 and 5 (correctness_output.txt).

## SQL comparison (author 5, one execution each)
| | B. Dapper (same SQL) | C. Dapper (tuned) |
|---|---|---|
| Logical reads on CqrsQuotes | 435 | 290 (33% fewer) |
| Scan count | 3 | 2 |
| CPU / elapsed ms | 16 / 64 | 15 / 70 |
| Sort in plan | Yes (Top N Sort) | Yes (Top N Sort) |

![same as EF](plan_same_as_ef.png)
![tuned](plan_tuned.png)

Both plans seek on IX_CqrsQuotes_AuthorId and then sort, because that index cannot return
rows in CreatedAt DESC order. Elapsed time in this single SSMS run is within noise, so the
loops below are the reliable comparison.

## Timing (in-process loop, fresh DI scope per call, Release, SQL logging off, 100 warm-up calls, one run per variant)

**Author 5 (20,000 quotes, 500 calls)**

| Variant | mean ms | p50 | p95 | p99 | alloc bytes/call |
|---|---|---|---|---|---|
| EF | 21.56 | 18.11 | 30.76 | 84.16 | 127,406 |
| Dapper (same SQL) | 17.19 | 14.86 | 29.23 | 36.48 | 8,011 |
| Dapper (tuned) | 12.14 | 10.49 | 21.05 | 25.51 | 8,014 |

**Author 1 (2 quotes, 1000 calls)**

| Variant | mean ms | p50 | p95 | p99 | alloc bytes/call |
|---|---|---|---|---|---|
| EF | 2.16 | 1.68 | 2.97 | 10.39 | 125,848 |
| Dapper (same SQL) | 0.49 | 0.46 | 0.63 | 0.90 | 8,122 |
| Dapper (tuned) | 0.49 | 0.45 | 0.71 | 0.98 | 8,120 |

| Ratio (mean) | Author 5 | Author 1 |
|---|---|---|
| EF / Dapper same SQL | 1.25x | 4.45x |
| Dapper same SQL / tuned | 1.42x | 0.99x |
| Allocation saved by Dapper | 93.7% | 93.5% |

The /bench endpoint used for timing is a throwaway in-process loop using Stopwatch, not part
of the feature.

## Rule: Dapper vs EF
EF Core is the default for writes and most reads. I drop to Dapper only for a read path that
is (1) hot, meaning measured and tied to a latency or throughput target, (2) read-only and
flat, returning a DTO and not an aggregate, and (3) still slow after the SQL and indexes were
checked. In my test, Dapper with the same SQL as EF was 1.25x faster on a heavy query and
4.45x faster on a trivial one, and it allocated 94% less, so EF's overhead is a roughly fixed
cost per call that matters on very cheap, very frequent queries and is hidden when the query
itself is expensive. Hand-tuned SQL added a further 1.42x on the heavy query, so query shape
and index mattered more than the ORM there. I keep writes, change-tracked work, domain rules
and cold paths on EF, because Dapper's gain is small for them and it costs hand-written SQL,
no compile-time checking and a risk of drifting from the EF version.

## Limits of this test
One machine, one local database, one run per variant, no network or concurrency. Variants ran
one after another, so caching and order can affect results. Differences under about 10% are
within noise. I did not test an (AuthorId, CreatedAt DESC) index, which would remove the sort.

## What I learned
- EF's overhead is a fixed cost per call (about 1.7 ms and 126 KB here), so Dapper was 4.45x
  faster on a trivial query but only 1.25x on a heavy one, where the SQL dominates.
- Comparing against Dapper with the same SQL as EF keeps the comparison fair.
- Fewer logical reads did not guarantee lower elapsed time in one run, so I repeated the test
  in a loop.

## What would break this
- Dapper's SQL is a plain string, so a renamed column breaks it at runtime and it can drift
  from the EF version unless a test compares them.
- Real load (network, concurrency, bigger data) would change the numbers.

## Files
- 01_load_data.sql: adds the 20,000-quote load author
- CqrsApi/: the project (Queries/GetAuthorSummary.cs, Queries/GetAuthorSummaryDapper.cs, Program.cs)
- correctness_output.txt, timing_output.txt, sql_stats.txt: evidence
- plan_same_as_ef.png, plan_tuned.png: execution plans