# Learning log

Notes written after each stage.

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

## Day 1 Piece 6: Entities, value objects, aggregate roots

- Learned: an entity has an identity that stays the same while its data changes (`Collection` has an `Id`). A value object has no identity and is equal when its values are equal, so a `record` fits (`CollectionItem(QuoteId, AddedAt)`). An aggregate root is the only way into a group of objects, so the rules for the whole group are checked in one place.

## Day 1 Piece 7: Build a real aggregate

- Added: `Collection` aggregate with `CollectionItem`, saved with EF Core owned types. Added `POST /api/collections`, `POST /{id}/items` and `DELETE /{id}/items/{quoteId}`, with `DomainException` mapped to 400.
- Learned: the rules live inside the aggregate, not in the endpoint. The name must be 3–80 characters, the owner is required, there are no duplicate quotes, and there are at most 50 items. `Items` is read-only from outside, so the only way to change the list is `AddItem` or `RemoveItem`. The private constructor is only for EF. Owned types mean items are saved with their collection and have no repository of their own. A broken rule is the caller's mistake, so it's a 400 and not a 500.

## Day 2 Piece 1: Dependency injection at depth

- Added: `IClock` with `SystemClock`, `IQuoteValidator`, and the first test project (`ClockTests`).
- Learned: the three lifetimes. **Singleton** (`SystemClock`) means one instance for the whole app, which is fine because it holds no state. **Scoped** (repositories, `DbContext`) means one instance per request, so everything in a request shares the same database unit of work. **Transient** (`QuoteValidator`) means a new instance every time it's asked for, which suits cheap, stateless objects. A singleton must never depend on a scoped service, or that service lives forever (a captive dependency). Reading `DateTime.UtcNow` directly makes time impossible to test. With `IClock`, the test swaps in a `FakeClock` through `ConfigureTestServices` and checks the exact timestamp.

## Day 2 Piece 2: Cancellation through layers

- Added: `GlobalExceptionHandler` now returns 499 when the client disconnects, and other cancellations become a logged 500. Added `CancellationTests`, which cancels a request partway through and checks for a 499 and that nothing was saved.
- Learned: where the token comes from. In Minimal APIs, a `CancellationToken` parameter is filled with `HttpContext.RequestAborted`, which fires when the client disconnects. It only helps if every layer passes it on (endpoint → repository → `SaveChangesAsync(ct)`), because cancellation is cooperative. Nothing is killed by force.
- Learned: why 499. It means "the client closed the request". The client never sees it, but logs and metrics do, so users leaving aren't counted as server errors. Since .NET 8, `UseExceptionHandler` sets 499 itself for client aborts, so my handler's branch is a safety net, and a cancellation I caused myself (like a timeout) is still a real 500.
- Learned: testing cancellation without flaky timing. A fake repository signals "started" and then waits on `Task.Delay(Timeout.Infinite, ct)`, so the test cancels at a known point. Every await has `WaitAsync(timeout)` so a bug fails fast instead of hanging. Removing `ct` made the test fail, which proved it really tests cancellation.
- Learned: four async traps:
  1. `Task.Run` for I/O in ASP.NET: it only moves the work to another thread while this one waits, so nothing is gained.
  2. `.Result` / `.Wait()`: they block a thread, can deadlock, and starve the thread pool. Use `await` all the way up.
  3. `ConfigureAwait(false)`: use it in reusable libraries. It's optional in ASP.NET Core apps because they have no `SynchronizationContext`.
  4. `async` with nothing to await: it builds a state machine for nothing. Make the method sync, or return `Task.FromResult`.
