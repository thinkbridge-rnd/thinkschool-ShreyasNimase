# Day 5 Piece 1: Diagnose a slow endpoint using traces

## Diagnosis

This trace showed the slow span was `GET /api/collections/{id}` (88 ms, 53 spans) because the endpoint loaded each of the collection's 50 quotes with its own query. Under it are 52 `DATA sqlite` spans in a staircase, and 50 of them are the identical `SELECT ... WHERE "q"."Id" = @p`. That is an N+1. Locally each round trip takes under 1 ms, so the evidence is the span count, not the milliseconds. With 1–5 ms of network latency to a production database, the same request would cost an extra 50–250 ms, and it would grow with every item. I'd fix it by loading all the quotes in one `WHERE Id IN (...)` query.

## Before: N+1

88.14 ms, 53 spans (1 server + 52 database)

![Before: 52 sequential sqlite spans](before.png)

## After: one IN query

11.57 ms, 4 spans (1 server + 3 database: two collection queries and one `IN (@ids1, ..., @ids50)`)

![After: 3 sqlite spans](after.png)

| Collection with 50 quotes | Before | After |
| ------------------------- | ------ | ----- |
| Database queries per request | 52 | 3 |
| Server time, warm calls | 70–87 ms | 10–18 ms |

## The fix

- [`QuoteRepository.GetByIdsAsync`](../../../quotes/quotes-api/QuotesApi/Repositories/QuoteRepository.cs) loads all the ids in one `Where(q => ids.Contains(q.Id))` query. The soft-delete filter still applies.
- [`GET /api/collections/{id}`](../../../quotes/quotes-api/QuotesApi/Endpoints/CollectionEndpoints.cs) makes one call, builds a dictionary by Id, and maps in the order the items were added.
- Regression test: `Get_Collection_LoadsQuotesInConstantQueries` in [`TracingTests.cs`](../../../quotes/quotes-api/Quotes.Tests.Integration/TracingTests.cs) counts the EF spans of one request (10 items, at most 3 queries). It failed on the N+1 code with 12 queries and passes after the fix, on SQLite and on SQL Server.

Not fixed on purpose: the collection is loaded twice (once by the owner check in `CollectionOwnerHandler`, once by the endpoint). That's a fixed cost of one extra query, not an N+1, and it's a possible further improvement.

## Reproduce

1. `docker compose -f quotes/quotes-api/docker-compose.otel.yml up -d` (Aspire UI on http://localhost:18888)
2. `dotnet run --project quotes/quotes-api/QuotesApi --launch-profile http`
3. `.\submissions\day5\piece1-slow-endpoint\seed.ps1` prints the id of a new collection with 50 quotes
4. Call `GET /api/collections/{id}` with a Bearer token a few times (the first call is cold start), then open Traces in Aspire.

## Bonus

[`slow-endpoints.kql`](slow-endpoints.kql) has two App Insights queries: one for slow endpoints and one that hunts for N+1 (database calls per request).
