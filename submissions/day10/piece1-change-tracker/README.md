# Day 10 piece1: EF Core change tracker and AsNoTracking

Small console project (ChangeTrackerDemo, .NET 10, EF Core 10) that reads dbo.QuotesBig
(100,000 rows, from Day 8) in SQL Server. Run with `dotnet run -c Release`. SaveChanges is
never called, so the table is not modified.

## The two query variants
```csharp
// With tracking (default)
var list = ctx.Quotes.OrderBy(q => q.QuoteId).Take(10000).ToList();

// Without tracking
var list = ctx.Quotes.AsNoTracking().OrderBy(q => q.QuoteId).Take(10000).ToList();
```

## Identity resolution and entity states
| Case | Same object when loaded twice? | Entities in tracker | State |
|---|---|---|---|
| Tracked | True | 1 | Unchanged, then Modified after editing |
| AsNoTracking | False | 0 | Detached |

## Timing and allocation (10,000 rows, 5 runs after a warm-up, Release build)
| Run | Tracked ms | Tracked KB | NoTracking ms | NoTracking KB |
|---:|---:|---:|---:|---:|
| 1 | 201.4 | 9,068 | 63.2 | 3,323 |
| 2 | 192.9 | 9,068 | 56.8 | 3,323 |
| 3 | 190.3 | 9,068 | 60.7 | 3,323 |
| 4 | 171.4 | 9,068 | 51.5 | 3,323 |
| 5 | 115.9 | 9,068 | 32.8 | 3,323 |
| **AVG** | **174.4** | **9,069** | **53.0** | **3,324** |

| | Time (ms) | Allocated (KB) |
|---|---|---|
| With tracking | 174.4 | 9,069 |
| Without tracking | 53.0 | 3,324 |
| Difference | about 70% faster | about 63% less memory |

![console output](console_output.png)

## When I would NOT use AsNoTracking
When I want to change the loaded entities and call SaveChanges(), because EF must track
them to detect the changes.

## What I learned
- The change tracker keeps every loaded entity and a copy of its original values, and
  gives back the same object if the same row is loaded twice in one context.
- AsNoTracking skips this, so a read-only query was about 3.3x faster and allocated about
  2.7x less memory for 10,000 rows.

## What would break this
- Edits to an entity loaded with AsNoTracking are not saved.
- A long-lived tracking DbContext keeps growing in memory.

## Files
- ChangeTrackerDemo/Program.cs: the demo and measurement
- ChangeTrackerDemo/QuotesContext.cs: the QuoteBig entity and DbContext
- console_output.png: screenshot of the run