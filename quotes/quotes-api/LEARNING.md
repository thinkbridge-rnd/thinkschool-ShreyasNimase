# Learning log

Notes written after each stage, in my own words.

## Stage 1: First endpoint

- Added: `GET /api/quotes` returning an in-memory list.
- Learned: `WebApplication.CreateBuilder` sets up the app, `MapGet` connects a URL to a function, and a `record` is a short way to define a data type.

## Stage 2: Four endpoints

- Added: GET by id, POST and DELETE, still using an in-memory list.
- Learned: route parameters like `{id}` fill function parameters by name, and the body is turned into an object automatically. POST returns 201 because something new was created, and DELETE returns 204 because there's nothing to send back.

## Stage 3: Validation

- Added: checks for author, text, page and size.
- Learned: bad input from the caller is a 400, not a 500, because the caller made the mistake and not the server. `ValidationProblemDetails` tells the caller which field failed and why.

## Stage 4: EF Core and SQLite

- Added: `Quote` entity, `QuoteDbContext`, an `InitialCreate` migration and startup migration.
- Learned: a migration is a versioned file that describes a schema change, so the database structure is tracked in Git. `Add` only marks a row for insertion, and `SaveChangesAsync` actually writes it. Data now survives a restart.

## Stage 5: Repository and dependency injection

- Added: `IQuoteRepository`, `QuoteRepository` and an `AddScoped` registration.
- Learned: the endpoints depend on the interface, not the class, so the implementation can be replaced. Scoped means one instance per HTTP request. The framework builds the objects and passes them into constructors, so I never write `new QuoteRepository`.

## Stage 6: Async, cancellation and logging

- Added: `CancellationToken` through every layer and `ILogger<QuoteRepository>`.
- Learned: `await` frees the thread while the database works instead of blocking it. Passing the token into EF stops the query when the client disconnects. Log messages use `{Placeholders}` so values stay searchable.

## Stage 7: Error handling and refactor

- Added: `GlobalExceptionHandler`, `AddInfrastructure()` and `MapQuoteEndpoints()`.
- Learned: unexpected errors are logged in full but the client only sees a generic `ProblemDetails` body, so internals aren't leaked. Extension methods keep `Program.cs` short, and it is now about 20 lines.
