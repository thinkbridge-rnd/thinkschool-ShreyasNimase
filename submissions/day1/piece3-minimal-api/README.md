# Day 1, Piece 3: Stand up an ASP.NET Core 10 minimal API

## What I built

The Quotes API: a small REST API for storing and retrieving quotes, built with ASP.NET Core 10
minimal APIs, EF Core and SQLite. The code is in [`src/QuotesApi`](../../../src/QuotesApi), not
copied here, so this folder only explains the piece. It has grown since Day 1 (login, refresh
tokens, collections, Azure), but the quote endpoints below are the ones from this piece.

## How I built it, in 7 stages

| Stage | What I added | What I learned |
| ----- | ------------ | -------------- |
| 1 | `GET /api/quotes` returning an in-memory list | `MapGet` connects a URL to a function, and a `record` is a short way to define a data type |
| 2 | GET by id, POST and DELETE, still in memory | Route parameters like `{id}` fill function parameters by name. POST returns 201 (something was created) and DELETE returns 204 (nothing to send back) |
| 3 | Validation of author, text, page and size | Bad input from the caller is a 400, not a 500. `ValidationProblemDetails` says which field failed and why |
| 4 | `Quote` entity, `QuoteDbContext`, an `InitialCreate` migration, migration at startup | A migration is a versioned file for a schema change, so the database structure is tracked in Git. `SaveChangesAsync` is what writes; data now survives a restart |
| 5 | `IQuoteRepository`, `QuoteRepository`, an `AddScoped` registration | Endpoints depend on the interface, so the implementation can be replaced. Scoped means one instance per HTTP request |
| 6 | `CancellationToken` through every layer and `ILogger<QuoteRepository>` | Passing the token into EF stops the query when the client disconnects. Log messages use `{Placeholders}` so values stay searchable |
| 7 | `GlobalExceptionHandler`, `AddInfrastructure()` and `MapQuoteEndpoints()` | Unexpected errors are logged in full but the client only gets a generic `ProblemDetails`. Extension methods keep `Program.cs` short |

## Endpoints

| Method and route | Result |
| ---------------- | ------ |
| `GET /api/quotes?page=1&size=10` | 200 with a page of quotes. `page` must be 1 or greater and `size` 1 to 100, otherwise 400 `ValidationProblemDetails` |
| `GET /api/quotes/{id}` | 200 with the quote, or 404 if it does not exist |
| `POST /api/quotes` | 201 with the new quote, or 400 for a bad author or text |
| `DELETE /api/quotes/{id}` | 204 when deleted, 404 if it does not exist |

Both GETs are public. POST and DELETE need a token today (added in a later piece). Any unexpected
error returns a generic 500 `ProblemDetails`, never the exception message.

## How to run it

```
dotnet run --project src/QuotesApi
```

It listens on `http://localhost:5011` and applies the EF Core migrations at startup, which creates
`quotes.db` on the first run. It needs `Jwt:Key` in user-secrets (see the setup in
[`docs/quotes-api.md`](../../../docs/quotes-api.md)). Ready-made requests are in
[`requests/quotes.http`](../../../requests/quotes.http).

## What would break this

- Passing a bad `page` or `size` and expecting data: the API answers 400, not an empty list.
- Forgetting the `AddScoped` registration for the repository: the app fails when the first request needs it.
- Not passing the `CancellationToken` down to EF: a query keeps running after the client has gone.
- Returning the exception message to the client instead of a generic `ProblemDetails`: it can leak internals.
