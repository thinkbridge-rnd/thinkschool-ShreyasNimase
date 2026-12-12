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

## Day 2 Piece 3: Domain tests

- Added: `QuotesApi.Tests.Domain`, a test project for `Collection`'s rules with no web host and no database: empty name, a name over 80 characters, the 51st item, a duplicate quote, removing a missing item, and add-then-remove. `RemoveItem` now throws on a missing item instead of doing nothing silently.
- Learned: domain tests are plain `new Collection(...)` plus method calls, so they run in milliseconds and test the rules directly. Writing the tests found a real gap: removing an item that wasn't there quietly succeeded, which hides caller bugs. `[Theory]` with `[InlineData]` runs one test for several bad inputs (null, empty, spaces).

## Day 2 Piece 4: Rich Quote model

- Added: `Quote.Create(...)` factory with private setters, `Text` that can't change after creation, and soft delete (`IsDeleted` plus a global `HasQueryFilter`).
- Learned: a rich model protects its own rules. The only way to make a `Quote` is `Create`, which trims and checks the lengths, so an invalid quote can't exist. Soft delete keeps the row but hides it: the query filter adds `WHERE NOT IsDeleted` to every query, so endpoints can't forget it. Deleting twice is a `DomainException`, because it's a caller mistake.

## Day 2 Piece 5: JWT, OAuth 2, OIDC: what each is for

- Learned: three terms that get mixed up.
  - **JWT** is a token *format*: signed JSON, readable by anyone, changeable by no one without the key. My API's own access tokens are JWTs, and so are Entra ID's tokens. A JWT is only as safe as how it's minted, validated and rotated.
  - **OAuth 2** is a *delegation* protocol: "the user lets app A call API B for them". It gives out an `access_token` meant for the API. It was never designed to say who the user is.
  - **OIDC** (OpenID Connect) is the *authentication* layer on top of OAuth 2. It adds the `id_token` (a JWT) that says who signed in. Entra ID, Google, GitHub and Auth0 all speak OIDC.
- Learned: which token goes where. The `id_token` is for the client app (its `aud` is the app's client ID). The `access_token` goes to the API on every request (its `aud` is the API). The `refresh_token` goes only to the token endpoint, never to an API.
- Exercise: a SPA signs users in with Microsoft Entra ID. What does it send to my API? **An `access_token` from Entra, which my API validates against Entra's JWKS** (its public signing keys), checking signature, `iss`, `aud` and `exp`. Not the `id_token` (wrong audience), not my own custom JWT (an extra issuer to secure, and it loses Entra's MFA and revocation), and not the refresh token.
- Learned: when to use what. For the Quotes API on its own: my own short-lived JWT access tokens (15 min) plus rotating refresh tokens (7 days), which is piece 7. For sign-in with an external identity provider (SSO): OIDC, and the API only validates the provider's access tokens.

## Day 2 Piece 6: JWT auth with my own issuer

- Added: `POST /api/auth/login`, a `Users` table (unique email, BCrypt `PasswordHash`), a dev user seeded from user-secrets, `TokenService` (HS256), `AddJwtBearer()`, and `RequireAuthorization()` on POST and DELETE. GET stays open.
- Learned: authentication is "who are you?" (`UseAuthentication` reads the Bearer token) and authorization is "are you allowed?" (`UseAuthorization` enforces `RequireAuthorization`). The order in `Program.cs` matters.
- Learned: a JWT is signed, not encrypted. Anyone can read it, but nobody can change it without the key. The key is 256 bits, lives in user-secrets, and is checked at startup. Validation checks issuer, audience, lifetime and signature, with `ClockSkew = 0` (the default 5 minutes would let an expired token work) and HS256 only (blocks `alg=none`).
- Learned: passwords use BCrypt because it is slow and salted. An unknown email still runs a BCrypt check on a dummy hash, so the response time doesn't reveal which emails exist. Wrong email and wrong password give the same 401.

## Day 2 Piece 7: Refresh tokens with rotation and reuse detection

- Added: `RefreshToken` model and `RefreshTokens` table (`TokenHash`, `UserId`, `FamilyId`, `CreatedAt`, `ExpiresAt`, `RevokedAt`, `ReplacedByTokenHash`), `RefreshTokenService` (issue, rotate, revoke), `POST /api/auth/refresh`, `POST /api/auth/logout`, `Jwt:RefreshTokenDays` (7), and `RefreshTokenTests` (7 tests).
- Learned: two tokens, two jobs. The access token (15 min) is a stateless JWT, fast but impossible to cancel, so it's short. The refresh token (7 days) is stored on the server, so it can be revoked, expired and tracked.
- Learned: store only a hash. If the database leaks, the attacker gets nothing usable. SHA-256 is right here and BCrypt isn't: the token is 64 random bytes, so it can't be guessed, and SHA-256 always gives the same hash, so the token can be looked up with `WHERE TokenHash = ...`. BCrypt's random salt would make lookup impossible.
- Learned: rotation means every refresh token is single-use. Using R1 burns it (`RevokedAt`, `ReplacedByTokenHash`) and returns R2. All tokens from one login share a `FamilyId`.
- Learned: reuse detection. A token that was already replaced should never come back. If it does, two parties hold it, and the server can't tell which is the thief, so it revokes the whole family and logs a `SECURITY` warning. The order of checks matters: "was it rotated?" must come before "is it active?", or reuse looks like an ordinary expired token and goes unnoticed. Other logins (other families) keep working.
- Learned: the same 401 for invalid and reuse, so an attacker learns nothing. Logout always returns 204 (idempotent, and it doesn't reveal which tokens exist). The new row and the burned old row are saved in one `SaveChangesAsync`, so they happen together or not at all.
- Learned: SQLite can't compare `DateTimeOffset` in SQL, so expiry is checked in C# (`token.IsActive(now)`) after loading the row. A `MutableClock` in the tests moves time forward 8 days to test expiry.
- What would break this: two refreshes at the same moment with the same token (a race), access tokens still working for up to 15 minutes after logout, and a table that grows forever without a cleanup job.

## Day 3 Piece 1: Entra ID as a second identity provider

- Added: an Entra app registration `QuotesApi` (single tenant, exposed API `api://{clientId}` with scope `access_as_user`, Azure CLI pre-authorized, `requestedAccessTokenVersion: 2`), an `Entra` section in `appsettings.json` (TenantId, ClientId), `EntraOptions` (with `Authority` and `Issuer` worked out from the tenant), `AuthSchemes` (`LocalJwt`, `Entra`, `LocalOrEntra`), a second JwtBearer scheme for Entra, a policy scheme that picks the scheme by `iss`, and `EntraAuthTests` (4 tests).
- Learned: delegating to an identity provider means my API never sees a password. Entra does the sign-in, MFA and lockout. My API only checks the token Entra signed.
- Learned: no Entra secret in my config. My own tokens are HS256 (one shared key signs and checks). Entra signs RS256 with a private key only Microsoft holds. Setting `Authority = https://login.microsoftonline.com/{tenant}/v2.0` makes the handler read `/.well-known/openid-configuration`, download the public keys (JWKS), and cache them, picking up new ones when Microsoft rotates its keys. Tenant ID and Client ID are public identifiers, so appsettings is fine.
- Learned: v1 and v2 tokens have different issuers (`sts.windows.net/{tenant}/` vs `login.microsoftonline.com/{tenant}/v2.0`). The API's registration decides which one clients get, not the client. Without `requestedAccessTokenVersion: 2` every Entra token would fail the issuer check with a 401.
- Learned: `aud` is the "To:" field. Entra v2 tokens carry the client ID, so I accept both `{clientId}` and `api://{clientId}`. A token meant for another API is rejected, so it can't be replayed against mine.
- Learned: a policy scheme is a router, not a validator. `ForwardDefaultSelector` reads `iss` without checking the signature, only to pick who validates. That's safe: a forged `iss` just goes to a handler whose keys didn't sign it, and gets a 401. An exact match on my tenant's issuer means everything else (no token, junk, my own tokens) falls back to the local scheme, so the old 401 + `WWW-Authenticate: Bearer` behaviour and all the Day 2 tests still work. The endpoints didn't change: the router is the default scheme.
- Learned: `CanReadToken` only checks the shape (`a.b.c`). `aaa.bbb.ccc` passed it and then made `ReadJsonWebToken` throw, which became a 500. Catching `ArgumentException` sends junk to the local scheme, so it's a 401.
- Learned: tests can't get a real Entra token, and CI has no network. The tests swap in a `StaticConfigurationManager` with the real issuer and a fake RSA "Entra" key. The router and the issuer, audience and lifetime checks are the same as in production.
- Tested with a real token: `az account get-access-token --resource api://{clientId}` then `curl -X POST /api/quotes` with `Authorization: Bearer ...` returned `201 Created`.
- What would break this: an app registration still on v1 tokens, a token requested for another resource, no outbound access to `login.microsoftonline.com` (the keys can't be fetched), and a second tenant (the exact issuer match rejects it). Entra users have no row in `Users` and their `sub` doesn't match mine, so a future "current user" feature has to map `oid`.

## Day 3 Piece 2: Authorization policies and claims

- Added:
  - `Policies` (policy and scope names as constants)
  - `ClaimsPrincipal.GetUserId()` (`sub`, or `oid` for Entra)
  - `quotes.read` + `quotes.write` scope claims in every local token
  - `Quote.OwnerId`, set from the token in `Quote.Create` (migration `AddQuoteOwner`)
  - two policies in `AddJwtAuth`: `can-write-quotes` on POST and `can-delete-own-quote` on DELETE
  - `QuoteOwnerRequirement` + `QuoteOwnerHandler` (scoped, gets `IQuoteRepository` from DI)
  - `TestAuth.MintTokenWithScopes`
  - `AuthorizationTests` (6 tests), and 2 new `EntraAuthTests`
- Learned: authentication and authorization are separate steps. A missing or invalid token is a 401 ("I don't know you"). A valid token without permission is a 403 ("I know you, but no"). Every 403 test uses a valid token, so it proves the policy failed and not the login.
- Learned: policies, not roles. An endpoint only says `.RequireAuthorization(Policies.CanWriteQuotes)`. How that's checked lives in one place, so I can change the rule without touching endpoints. A role is a label that can be renamed or sent differently by each issuer.
- Learned: `RequireClaim("scope", "quotes.write")` compares the whole claim value. My tokens send `scope` as a JSON array (one claim per value), but Entra sends `scp` as one string, `"quotes.read quotes.write"`, which would never match. So the policy uses `RequireAssertion`: read `scope` or `scp`, split on spaces, look for `quotes.write`. The test `EntraToken_WithSeveralScopesInOneString_Returns201` proves the split works.
- Learned: a rule that depends on data ("only your own quote") can't be a claim. A requirement is just the rule's name. The handler holds the logic, comes from DI, and so can use the repository. For an endpoint policy, `context.Resource` is the `HttpContext`, so the handler reads `{id}` from the route. It fails closed: it never calls `Fail()`, it just doesn't call `Succeed()`. A missing quote is let through, so the endpoint answers 404 instead of a 403 that would hint the quote exists.
- Learned: the owner comes from the signed token (`sub`/`oid`), never from the request body. Otherwise anyone could claim any quote. (`CreateCollectionRequest.OwnerId` still comes from the body. That's a gap to fix.)
- Learned: the handler is scoped because it uses `IQuoteRepository` → `QuoteDbContext`, which is one per request.
- What would break this:
  - Quotes created before the migration have `OwnerId = ""`, so nobody can delete them.
  - Every local user gets `quotes.write`, and removing it only takes effect when their token expires.
  - The same person via local login and via Entra is two different owners (`sub` vs `oid`).
  - The handler and `DeleteAsync` each load the quote: 2 queries, and a small check-then-act gap (harmless here, since owners never change).

## Day 3 Piece 3: Lockdown

- Added:
  - a `FallbackPolicy` (`RequireAuthenticatedUser`), with `.AllowAnonymous()` on the `/api/auth` group and the two quote GETs
  - `can-edit-own-collection` (write scope + `CollectionOwnerRequirement` / `CollectionOwnerHandler`), and a shared `HasWriteScope` used by both scope-based policies
  - `CreateCollectionRequest(Name)` only: the collection owner now comes from the token. This closes the gap noted in piece 2.
  - policies on all three collection endpoints: `can-write-quotes` on create, `can-edit-own-collection` on add/remove item
  - `CollectionAuthorizationTests` (7 tests), `EndpointPolicyGuardTests`, and a `RefreshTokenTests` case for the revoked-chain limit
  - `.github/workflows/quotes-api.yml`: runs the domain and integration tests on push/PR under `quotes/`
  - `CancellationTests` now uses `TestAuth.CreateFactory` and sends a Bearer token
- Learned: the fallback policy only applies to endpoints that name no policy. A named policy replaces it. So `.RequireAuthorization(Policies.X)` still decides POST and DELETE, and public endpoints must say `.AllowAnonymous()` on purpose.
- Learned: the fallback makes a forgotten endpoint *safe* (401 instead of open), but "logged in" is usually the wrong rule. The guard test makes it *visible*: it reads `EndpointDataSource`, and fails naming the route if a POST/PUT/DELETE has no named policy and no `.AllowAnonymous()`. It also checks that it found endpoints at all, so it can't pass by finding nothing.
- Learned: one policy can mix a claim check and a resource check. Every requirement must pass, so `can-edit-own-collection` needs `quotes.write` AND ownership. Pulling the scope split into `HasWriteScope` keeps the Entra `scp` handling in one place.
- Learned: `CancellationTests` built its own factory without `Jwt:Key`. It only passed on my machine because of user-secrets. CI has none, so `ValidateOnStart` would have thrown. Locking the endpoint also meant it needed a token, or the request would stop at 401 and never reach the blocking repository. Using `TestAuth.CreateFactory` fixed both problems.
- Learned: revoking a refresh chain does not kill access tokens already issued. They are signed JWTs checked without the database, so they work until `exp` (up to 15 min). A test now documents this limit.
- What would break this:
  - The guard skips GET and HEAD, so a GET that should be private relies only on the fallback (logged-in is enough).
  - Collections created before this piece keep whatever owner the request body sent.
  - The handler and the endpoint each load the collection: 2 queries per item change.
  - The CI `paths` filter means a change outside `quotes/` that affects the build (e.g. a root `Directory.Build.props`) won't trigger it.

## Day 3 Piece 4: Unit tests with xUnit, FluentAssertions and NSubstitute

- Added:
  - `Quotes.Tests.Unit`: xUnit + FluentAssertions + NSubstitute, referencing `QuotesApi`
  - `TestDoubles/FakeClock`: a hand-written `IClock` whose `UtcNow` the test sets and moves forward
  - 8 test classes, one per production class:
    - `QuoteTests`, `UserTests`, `RefreshTokenTests`, `JwtOptionsTests`
    - `JwtOptionsValidatorTests`, `EntraOptionsValidatorTests`
    - `TokenServiceTests`, `RefreshTokenServiceTests`

    That's 46 methods and 69 cases, all passing in about 4 s.
  - `JwtOptionsValidator` and `EntraOptionsValidator` (`IValidateOptions<T>`), replacing the inline `.Validate(lambda)` calls in `AuthExtensions`. `.Bind` and `.ValidateOnStart` stay.
  - A "Unit tests" step in `.github/workflows/quotes-api.yml`, before the domain and integration tests.
- Learned: the testing pyramid. This piece has 69 unit cases in about 4 s, against 37 integration tests in about 12 s. Unit tests pin each rule (every guard, every boundary like 200 vs 201 chars or "exactly at `ExpiresAt`"), so there can be many of them. Integration tests stay few and prove the wiring: DI, middleware, HTTP status codes.
- Learned: write code so it can be tested. The options rules were lambdas inside DI setup, so the only way to test them was to start the whole app. As an `IValidateOptions<T>` class they are a plain `Validate(name, options)` call. A bonus: the validator collects every failure, so a broken config reports all its problems at once. A bad `Jwt:Key` used to crash startup with a raw `InvalidOperationException`; now it is a normal options validation failure with the same message.
- Learned: fake vs mock. `FakeClock` is a fake: a real tiny implementation with state I control. `ITokenService` is an NSubstitute stub, so the test knows the raw refresh token that comes back (`"refresh-2"`) and can look up its hash. `DidNotReceive().CreateTokens(...)` proves that a rejected refresh never mints new tokens.
- Learned: AAA with no hidden setup. Each test reads top to bottom, with no constructor, no shared fields and no `[SetUp]` to scroll to, so a failing test explains itself. The cost is some repetition, which is fine in tests. The one helper, `NewInMemoryDb()`, is called visibly in every test that uses it.
- Learned: `RefreshTokenService` uses the concrete `QuoteDbContext`, so its tests need a real database. SQLite `:memory:` is the same provider as production, and each test gets its own. The connection must stay open or the database disappears, and `contextOwnsConnection: true` closes it when the context is disposed.
- Learned: `[Theory]` + `[InlineData]` runs one test body for many inputs, including `null` for a `string?` parameter. Each case shows up separately in the test output, so a failure names the exact input.
- What would break this:
  - The tests assert exact error messages, so rewording a message breaks them. That's on purpose, because the API returns those messages to callers, but it is a cost.
  - Unit tests build classes with `new` and stub `ITokenService`, so a missing or wrong DI registration passes here. Only the integration tests catch it.
  - The `RefreshTokenService` tests depend on EF Core and SQLite, so they're slower than pure unit tests (the first one takes about 2 s to warm up EF). A repository interface would let them use a stub instead.
  - `Quote.Create` is tested both here and in `QuotesApi.Tests.Domain` (`QuoteTests` in each), so a rule change means updating two places until the projects are merged.
  - Nothing tests two refreshes racing with the same token. Unit tests run one call at a time.

## Day 3 Piece 6: Integration tests (WAF + in-memory SQLite)

- Added:
  - `Quotes.Tests.Integration`: xUnit + FluentAssertions + `Microsoft.AspNetCore.Mvc.Testing`, referencing `QuotesApi`
  - `Infrastructure/QuotesApiFactory`: a `WebApplicationFactory<Program>` subclass. It opens one `SqliteConnection("DataSource=:memory:")` per factory and keeps it open, sets environment `Testing` and a fixed test `Jwt:Key`, and in `ConfigureTestServices` replaces the `QuoteDbContext` registration and `IClock`. Helpers: `CreateUserAsync`, `CreateAuthedClient(user, scopes?)`, `LoginAsync`.
  - `Infrastructure/FakeClock`: same shape as the unit-test one
  - 19 tests in 5 classes:
    - `MigrationsTests` (2): every migration applied, none pending
    - `QuotesEndpointsTests` (9): list, paging validation, 404, POST 401/201/400/403, DELETE as owner and as someone else
    - `AuthEndpointsTests` (4): login 200/401/400, and refresh → logout → refresh 401
    - `CollectionsEndpointsTests` (2): create + add existing/missing quote, and another user's edit gets 403
    - `IsolationTests` (2): each adds one quote and expects exactly one in the database
  - An "Integration tests (WAF)" step in `.github/workflows/quotes-api.yml`
- Learned: `WebApplicationFactory` runs the real `Program.cs` on a `TestServer`. There's no port and no network, but routing, auth, policies, model binding, EF Core, migrations and ProblemDetails are all real. So these tests catch wiring bugs that unit tests can't, like a missing policy, a wrong DI registration or a wrong JSON name.
- Learned: `ConfigureTestServices` runs after the app's own registrations, so it can remove them and add test versions. Since EF Core 9, `AddDbContext` also registers an `IDbContextOptionsConfiguration<T>`. Removing only `DbContextOptions<T>` isn't enough, because the app's `UseSqlite("quotes.db")` would still be applied.
- Learned: an in-memory SQLite database exists only while a connection to it is open. The factory opens one connection, every `DbContext` reuses it, and disposing the factory closes it, which deletes the database. One factory per test means one database per test. `IClassFixture` would share one database across a class, so I don't use it.
- Learned: the fake clock starts at the real current time, truncated to whole seconds. `TokenService` stamps `iat`/`exp` from `IClock`, but JwtBearer checks them against real time. A clock set to, say, 2026-01-01 would make every token look expired. The POST test checks `createdAtUtc` equals the fake clock time exactly, which proves the override reached the endpoint.
- Learned: assert the ProblemDetails body, not just the status code. The tests check `application/problem+json`, `title`, and the `errors` keys (`page`, `size`, `email`, `password`). A 400 from the wrong place would otherwise still pass.
- Learned: the isolation tests really do catch sharing. With the connection made `static` for a quick check, the second test failed because the first test's user was already there (unique email index).
- What would break this:
  - A fake clock set far from real time makes every JWT fail with 401.
  - Closing the SQLite connection early, or using `Pooling`, makes the database disappear in the middle of a test.
  - Not removing `IDbContextOptionsConfiguration<>` makes the tests silently write to `quotes.db`.
  - SQLite is not the production database (collation, concurrency, `DateTimeOffset` in SQL), so the next step is Testcontainers.

## Day 3 Piece 7: SQL Server integration tests with Testcontainers

- Added:
  - `Microsoft.EntityFrameworkCore.SqlServer` 10.0.13 and a `Database:Provider` setting (`Sqlite`, the default, or `SqlServer`) in `AddInfrastructure`. Dev and the other test projects are unchanged.
  - `SqlServerQuoteDbContext : QuoteDbContext` (same model, own type) and a protected `QuoteDbContext(DbContextOptions)` constructor for it
  - `Migrations/SqlServer/InitialSqlServer`: the SQL Server migration set. The 6 SQLite migrations are untouched.
  - design-time factories for both contexts, so `dotnet ef --context X` always gets the right provider
  - `Testcontainers.MsSql` 4.17.0 and `Infrastructure/SqlServerContainerFixture`: one `mcr.microsoft.com/mssql/server:2022-latest` container per test run, shared through an xUnit collection fixture (`SqlServerCollection`)
  - `QuotesApiFactory` is now abstract (helpers, JWT key, fake clock). `SqliteQuotesApiFactory` is the piece 6 code moved as it was. `SqlServerQuotesApiFactory` gives each test its own `quotes_<guid>` database on the container and drops it on dispose.
  - the 5 test classes are abstract with a `CreateFactory()` hook. `Sqlite/` and `SqlServer/` hold thin subclasses, tagged `[Trait("Db", ...)]`. 19 tests × 2 databases = 38, all passing.
  - CI: the integration step is split into SQLite, "Pull SQL Server image", and SQL Server
  - a direct `System.Security.Cryptography.Pkcs` 10.0.16 reference. The SqlServer provider pulled in 9.0.11 through `Microsoft.Data.SqlClient` 6.1.7, and NuGet audit flagged it (`NU1903` high, `NU1902` moderate). A direct reference overrides a transitive one. Check `dotnet list package --vulnerable --include-transitive` after adding any package.
- What SQL Server caught:
  - `CollectionItem.QuoteId` was an `IDENTITY` column. It's part of the owned type's composite key `(CollectionId, QuoteId)`, and EF's convention makes the non-FK `int` key part database-generated. SQLite never autoincrements a composite key, so piece 6 passed. On SQL Server, `AddItem_ExistingAndMissingQuote_Returns200Then404` failed with `Cannot insert explicit value for identity column in table 'CollectionItem' when IDENTITY_INSERT is set to OFF`. In production, adding any quote to a collection would have been a 500. Fix: `items.Property(i => i.QuoteId).ValueGeneratedNever()`. The SQLite model didn't change, so it needed no SQLite migration.
  - I also saw it in the generated migration before any test ran (`QuoteId ... .Annotation("SqlServer:Identity", "1, 1")`). Reading a generated migration is a review step, not a formality.
- Learned: a migration belongs to one provider. It records column types (`TEXT` vs `nvarchar(200)`, `INTEGER` vs `int IDENTITY`, `datetime2`, `datetimeoffset`). To support two providers, give each its own context type: EF ties migrations to the exact type in `[DbContext(typeof(...))]`. The app still resolves `QuoteDbContext`, via `AddDbContext<QuoteDbContext, SqlServerQuoteDbContext>`.
- Learned: `dotnet ef` treats a design-time factory for a *derived* context as a match for its base. After adding the SQL Server factory, `--context QuoteDbContext` silently got the SQL Server context. A second factory pins `QuoteDbContext` to SQLite.
- Learned: Testcontainers starts a real container from the test and removes it afterwards. The Ryuk helper container cleans up even if the test process crashes. The port is random and the `sa` password is generated at runtime, so no secret is stored in the repo. The container takes about 10–20 s to start, so it's shared (collection fixture). Isolation comes from one database per test, and `MigrateAsync()` in `Program.cs` creates that database. The factory only sets `Database:Provider` and `ConnectionStrings:Quotes` with `UseSetting`; it swaps no services.
- Learned: xUnit v2 has no assembly fixture. A collection fixture is how you share one expensive resource, and tests in one collection run one after another. Inherited `[Fact]`s run in every concrete subclass, so one abstract test class can cover two databases.
- Learned: the first local run pulled the image (about 2.5 min). After that the full 38-test run takes about 1.6 min. On GitHub-hosted runners every job starts empty, so CI pulls the image on every run.
- Learned: not everything I expected was a SQL Server bug. `DateTime` comes back as `Kind = Unspecified` from SQLite too, and `DateTime ==` ignores `Kind`. Emails are lowercased in `User.Create`, so the case-insensitive collation can't cause a clash through the API.
- What would break this:
  - Docker not running: the SQL Server tests fail in `InitializeAsync`. `--filter "Db!=SqlServer"` skips them.
  - A model change with a migration for only one provider: the two sets drift apart. Run `has-pending-model-changes` for both contexts.
  - A test that forgets to dispose its factory leaves its `quotes_<guid>` database behind until the container is removed.
  - ARM machines (Apple Silicon) can't run the `mssql/server` image natively.
  - `2022-latest` moves. A new cumulative update could change behaviour between runs; pinning a CU tag would make runs repeatable.

## Day 4 Piece 1: CI with GitHub Actions

- Added:
  - `QuotesApi.slnx` with all 5 projects, so `dotnet restore`, `build --no-restore` and `test --no-build` each run once
  - `coverlet.runsettings`: cobertura, only `[QuotesApi]*`, excludes the EF-generated `Migrations/**` and generated-code attributes
  - `.github/workflows/ci.yml`, one job `build-and-test` on push (all branches) and PRs to `main`, no path filters. Test uses the TRX logger and `XPlat Code Coverage`. ReportGenerator merges the 4 cobertura files. The TRX files and the HTML report are uploaded with `if: ${{ !cancelled() }}`. The last step reads `.summary.linecoverage` with `jq` and fails below 70%.
  - deleted `quotes-api.yml` (it ran the same tests with path filters)
  - `coverage-report/` in `.gitignore`
- Result: 168 tests (69 unit, 24 domain, 37 auth, 38 integration on SQLite + SQL Server), all green. Merged line coverage 97.9% (538/549), branch 95%. The only uncovered classes are the two `dotnet ef` design-time factories.
- Learned: a step fails when its command exits non-zero, so a red `dotnet test` fails the job with no extra work. Coverlet only collects; it never enforces a threshold, so the gate is my own step. Artifacts upload with `!cancelled()` because a failed run is exactly when I need the TRX. Without `--results-directory` each test project writes to its own `TestResults/`, so the four `test-results.trx` files don't overwrite each other.
- Learned: a required status check with a `paths:` filter never reports on a PR that doesn't touch those paths, so the PR waits forever. The required check name is the job name (`build-and-test`), and it only shows up in the branch-protection search after one run.
- What would break this:
  - renaming the job: branch protection still waits for `build-and-test`
  - `jq` missing on the runner (it's preinstalled on `ubuntu-latest`, not on Windows)
  - MCR outage or `2022-latest` changing: the SQL Server tests fail and block every merge
  - a flaky test blocks merges just like a real failure
  - adding folders to `ExcludeByFile` can hide untested code and still pass the gate, and 70% line coverage says nothing about assertion quality

## Day 4 Piece 2: Drive auth coverage to 80%+

- Added:
  - `EntraToken_WithoutOid_Returns403` (written first; it failed with 400) and an `includeOid` switch on `MintEntraStyleToken`
  - `HasUserId` in `AuthExtensions`, required by `can-write-quotes` and `can-edit-own-collection` next to the write scope. The domain and handler checks stay as defence in depth.
  - unit tests: `GetUserId` (sub, oid, both: sub wins, neither: null), the `AddInfrastructure` guards (SqlServer without a connection string, the typo `SqlSever`, lower-case `sqlserver` resolves `SqlServerQuoteDbContext`), and both design-time factories (provider + which migration set they see)
  - domain tests: blank Collection owner, and `MarkReplaced` with a blank replacement hash (also checks the token is left unrevoked)
  - CI gate 70% → 80%
- Result: 184 tests green. 100% line (550/550), 99% branch (99/100), up from 97.9% / 95%.
- Learned: the most surprising uncovered branch was the "neither `sub` nor `oid`" path in `GetUserId`. A validly signed Entra token with `quotes.write` but no `oid` passed authentication and the scope policy, then `Quote.Create` returned 400 "OwnerId is required". That blamed the request body for an identity problem. The rule "a writer must be an identifiable user" was checked in the domain and in both owner handlers, but not in the policy that guards the door. Now it is, and the answer is 403 before the endpoint runs.
- Learned: covering a branch is only worth it if the test would fail on a real regression. The `GetUserId` "both" case catches a swapped `??` order. The `MarkReplaced` test checks nothing was half-applied, not just that it threw. The design-time factory tests pin the Day 3 trap where the SQL Server factory hijacked `--context QuoteDbContext`.
- Learned: the merged report says 99% branch, but the last branch does run. Line 27 is hit 58 times and line 28 57 times, so the typo test takes the `else`. Each project's cobertura file only records "50% (1/2)", not which half ran, so ReportGenerator can't combine the halves. I didn't add a test just to move the number.
- What would break this:
  - an IdP that puts the user id in a claim other than `sub`/`oid` (for example `nameid`): every write gets 403
  - a new write policy that forgets `HasUserId` brings the 400 back for that endpoint
  - Docker hanging mid-run (it happened here): all 19 SQL Server tests fail in 1 ms with `DockerUnavailableException`, and coverage drops with them
  - 100% line coverage says nothing about assertion quality; a test with no assertion still counts

## Day 4 Piece 3: Logs, metrics, traces

- Quiz answer: a customer's request was slow at 11:42 and I need the slowest DB query in its chain, so the right tool is the distributed trace for that request. The p99 chart only shows that something was slow overall. Log lines at that timestamp mix many requests and have no timings per span. CPU charts say nothing about one request.
- Learned: logs answer "what happened in this request", metrics answer "how many / how fast / p99" cheaply because they're pre-aggregated, and traces answer "where did the time go or the error start". A correlation id on every log line and metric attribute links them.

## Day 4 Piece 4: Serilog + correlation IDs

- Added:
  - `Serilog.AspNetCore` 10.0.0 and `Serilog.Sinks.Console`. 11.0.1 was the latest, but it raised `System.Text.Json` to 11.0.0, which has a high-severity advisory, so I pinned 10.0.0.
  - a `"Serilog"` section instead of `"Logging"`: Default Information, overrides `Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore` at Warning, a console template that prints `{CorrelationId}` and `{Properties:j}`, and `Enrich: FromLogContext`. `appsettings.Development.json` only overrides `Microsoft.EntityFrameworkCore.Database.Command` to Information. I tried Debug first, but it adds about 5 extra lines per query (Creating, Created, Initialized, Executing, Closing). The SQL itself is in "Executed DbCommand", which EF logs at Information, so Information gives one line per query.
  - `builder.Services.AddSerilog((services, lc) => lc.ReadFrom.Configuration(...).ReadFrom.Services(services).Enrich.FromLogContext())`
  - `Extensions/LoggingExtensions.cs`: `UseCorrelationId()` pushes `CorrelationId = HttpContext.TraceIdentifier` into `LogContext` and sets the `X-Correlation-ID` response header
  - pipeline order: `UseCorrelationId`, then `UseSerilogRequestLogging`, then `UseExceptionHandler`, then the rest. The request summary line and error logs carry the id too.
  - `Get_AnyEndpoint_ReturnsCorrelationIdHeader` in `QuotesEndpointsTests`, so it runs on SQLite and SQL Server
- Result: 186 tests green, 100% line coverage (560/560). In Development one `POST /api/quotes` gave the EF SQL lines, `Created quote 10 by Grace Hopper` and `HTTP POST /api/quotes responded 201`, all with the same `CorrelationId` as the `X-Correlation-ID` header. In Production there were no SQL lines, and neither environment showed `Microsoft.AspNetCore` Info lines.
- Learned: levels belong in config, so I can turn EF SQL on in dev, or one noisy category down in prod, without a rebuild. The parent override (`Microsoft.EntityFrameworkCore` at Warning) hides SQL everywhere, and the more specific `Database.Command` key in dev brings it back: the longest matching category wins.
- Learned: Serilog already has a built-in `TraceId` (the W3C Activity trace id, also in the ProblemDetails `traceId`). A property with the same name would be confusing or shadowed, so mine is `CorrelationId`. `TraceIdentifier` is Kestrel's `connection:request` id, not the W3C trace id.
- Learned: `using (LogContext.PushProperty(...)) return next();` pops the property as soon as `next()` returns its Task, which is before the async work finishes, so later lines would lose the id. `await next()` inside the `using` keeps it for the whole request.
- Learned: no static `Log.Logger` / `CreateBootstrapLogger`. A bootstrap logger can only be frozen once, and the integration tests start many `WebApplicationFactory` hosts in one process. `AddSerilog` gives each host its own logger.
- Learned: structured templates (`"Created quote {QuoteId}"`) make `QuoteId` a field I can query. `{Properties:j}` only prints properties that aren't already in the message, which is why `QuoteId` isn't repeated.
- What would break this:
  - `TraceIdentifier` is per process. Behind a load balancer, or when another service calls us, the id doesn't follow the request. That needs an incoming `X-Correlation-ID` header (or the W3C `traceparent`) to be accepted and passed on.
  - EF logs parameter values as `?` unless `EnableSensitiveDataLogging()` is on. Turning that on in the wrong environment would put user data in the logs.
  - a typo in a category name in the `Override` section fails silently: the level just doesn't change

## Day 4 Piece 5: OpenTelemetry tracing

- Added:
  - `OpenTelemetry.Extensions.Hosting`, `.Instrumentation.AspNetCore`, `.Instrumentation.Http` and `.Exporter.OpenTelemetryProtocol` 1.21.0, plus `.Instrumentation.EntityFrameworkCore` `[1.21.0-beta.2]`, pinned exactly because it's still a beta. The vulnerability check found `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg, high). It was already on `main`, pulled in by IdentityModel through JwtBearer and SqlClient, not by OTel. I pinned 10.0.16, the same way as the Pkcs pin.
  - `Extensions/TelemetryExtensions.cs`: a static `ActivitySource("QuotesApi")` and `AddTelemetry()`, which is `AddOpenTelemetry().ConfigureResource(AddService("quotes-api")).WithTracing(...)` with the AspNetCore, EF Core and HttpClient instrumentation. `AddOtlpExporter` is added only when `OpenTelemetry:OtlpEndpoint` is set (only in `appsettings.Development.json`).
  - `Program.cs`: `builder.Services.AddTelemetry(builder.Configuration)`, DI only, with no static `Sdk.CreateTracerProviderBuilder()`
  - a custom span `refresh-token.rotate` in `RefreshTokenService.RotateAsync`. A thin wrapper starts the span and tags `rotate.outcome` from the result. The core sets `user.id` and `token.family_id`, and on reuse it adds a `token.reuse_detected` event and sets the status to Error.
  - `{TraceId} {SpanId}` in the Serilog output template
  - `docker-compose.otel.yml`: the standalone Aspire dashboard (`mcr.microsoft.com/dotnet/aspire-dashboard:13.6.5`). It receives OTLP on 18889 (gRPC) and 18890 (HTTP) inside the container, so the compose file maps host 4317 → 18889 and 4318 → 18890, and the app keeps the standard `localhost:4317`. `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true` skips the login token, which is for local use only.
  - `TracingTests` (on SQLite and SQL Server) with `OpenTelemetry.Exporter.InMemory`: a server span with EF spans under it, the rotate span with `user.id` and no token or email in any tag, an incoming `traceparent` continuing the trace, and the OTLP exporter registered only when the endpoint is set
- Result: 196 tests green, 100% line coverage (578/578). Running locally, the dashboard's Traces page showed `GET /api/quotes/` with a sqlite span under it. `POST /api/auth/refresh` showed `refresh-token.rotate` (`rotate.outcome=Success`, `user.id=1`) with 4 EF spans under it. Each EF log line carries the SpanId of its own EF span.
- Learned: `Activity` is .NET's span, and `ActivitySource` is the tracer. The OTel SDK only *listens*: if nothing listens to a source, `StartActivity` returns null and costs almost nothing, hence `activity?.` everywhere.
- Learned: Serilog's `TraceId` equals the OTel trace id because both read `Activity.Current`. Nothing has to be wired between logs and traces, as long as the log line is written inside the span.
- Learned: ASP.NET Core's and EF's `ActivitySource`s are process-wide, so in the tests every host's TracerProvider also sees spans from tests running in parallel. Each test sends its own `traceparent` and filters by that TraceId. With TestServer, the server span ends *after* the client has the response, so the test waits for it.
- Learned: `AddOtlpExporter(o => ...)` applies its options when the exporter is built, not through `IConfigureOptions`, so the on/off test checks for the exporter's `IOptionsFactory<OtlpExporterOptions>` registration.
- Learned: OTLP decouples the app from the viewer. The app only knows "send OTLP to `localhost:4317`", so any OTLP viewer can sit behind that port by changing only the compose file. The dashboard's own OTLP ports (18889/18890) are hidden behind the port mapping.
- What would break this:
  - sampling, or exporter backpressure (a full batch queue), drops spans silently
  - work started with `Task.Run` or fire-and-forget that outlives the request loses its parent, so it becomes a separate root trace or no trace at all
  - the unpinned beta EF instrumentation package could change span names or tags on upgrade. That is why it's pinned exactly.
  - PII in tags: an email or token in `SetTag` goes to every trace backend
  - an unreachable OTLP endpoint fails silently: requests work, but there are no traces and no error in the logs
  - the Aspire dashboard keeps telemetry in memory only, so a restart loses every trace. It's a dev tool, not a trace store. Running it with anonymous access on a shared machine exposes the telemetry to anyone who can reach it.

## Day 4 Piece 6: Azure App Insights

- Added:
  - `Azure.Monitor.OpenTelemetry.AspNetCore` 1.6.0. The name in the task, `Microsoft.Azure.Monitor.OpenTelemetry.AspNetCore`, doesn't exist on NuGet. The distro uses OTel 1.21.0, the same as the existing packages. Also `Azure.Extensions.AspNetCore.Configuration.Secrets` 1.5.2 (the Key Vault config provider) and `Azure.Identity` 1.21.0 (`DefaultAzureCredential`). `dotnet list package --vulnerable --include-transitive` was clean.
  - Azure resources (az CLI, `rg-quotes-dev`, centralindia): Log Analytics `log-quotes-sn01`, workspace-based App Insights `appi-quotes-sn01`, an RBAC Key Vault `kv-quotes-sn01` with the *Key Vault Secrets Officer* role for me, and the secret `ApplicationInsights--ConnectionString`, written from a temp file so it never shows in the terminal. Also an email action group `ag-quotes-sn01` and the log search alert `quotes-slow-post` (avg `POST /api/quotes` > 500 ms over 5 min, checked every 5 min, severity 2).
  - `Program.cs`: `AddAzureKeyVault(uri, new DefaultAzureCredential())`, only when `KeyVault:Uri` is set (user-secrets only), and `writeToProviders: true` on `AddSerilog`
  - `TelemetryExtensions`: `UseAzureMonitor(o => o.ConnectionString = ...)` on the existing `AddOpenTelemetry()` builder, only when `ApplicationInsights:ConnectionString` is set, plus an HttpClient filter `IsAzureMonitorIngestion` that skips `*.applicationinsights.azure.com`
  - `TestAuth` blanks `KeyVault:Uri` and `ApplicationInsights:ConnectionString`
  - tests: `AddTelemetry_AppInsightsConnectionSet_RegistersAzureMonitor` and `..._NotSet_RegistersNoAzureMonitor` (SQLite and SQL Server; a fake `.invalid` endpoint, with live metrics and offline storage off), and `TelemetryExtensionsTests` (6 cases for the filter, including a look-alike host)
- Result: 206 tests green, 100% line coverage (583/583). Running locally against Key Vault, `requests`, `dependencies`, `traces` and `customMetrics` all arrived in App Insights. The "slowest 10 in the last hour" query showed the run: `POST /api/auth/login` 1126 ms (the first request: JIT, BCrypt, first DB use), then `POST /api/quotes/` 216 ms down to 6 ms.
- Learned: `UseAzureMonitor` throws at startup without a connection string, so it gets the same "only when configured" guard as the OTLP exporter. Calling it on the existing builder keeps one pipeline, so the custom `rotate` span goes to Aspire and App Insights alike.
- Learned: the Key Vault secret name uses `--` for `:` (names can't contain `:`), so `ApplicationInsights--ConnectionString` arrives as a normal config key. The code never knows the value came from Key Vault.
- Learned: `AddSerilog` replaces the logger factory, so the OTel logger provider gets nothing until `writeToProviders: true`.
- Learned: a test host without `UseEnvironment` runs as Development and reads user-secrets. When I set `KeyVault:Uri` while the tests were running, `QuotesApi.Tests` sent test traffic to App Insights: DELETEs, 401s and `ReuseDetected` that I never sent by hand, each row twice because several hosts in one process export the same process-wide spans. `TestAuth` now blanks both keys.
- Learned: HttpClient instrumentation traced the exporter's own uploads (`POST /v2.1/track` as dependencies), a self-telemetry loop. A filter on the ingestion host ended it: the last such dependency was before the restart.
- Learned: a brand-new App Insights resource can lag 5-10 minutes, and the exporter keeps unsent data in offline storage and retries, so "nothing yet" isn't "broken". The distro also samples by rate by default: 7 of 12 requests sent within about half a second showed up.
- Learned: in KQL, `last` is a reserved word (`latest=max(timestamp)` works), and a `2>$null` around a polling query hid that error, so the loop just looked like "no data".
- What would break this:
  - an expired `az login` locally, or a missing vault role or managed identity in Azure: `AddAzureKeyVault` throws and the app doesn't start
  - a rotated or deleted App Insights resource whose new connection string isn't in Key Vault: requests work but telemetry stops silently
  - removing `writeToProviders: true`: traces arrive, logs don't
  - renaming the route: the alert's `startswith 'POST /api/quotes'` matches nothing and never fires
  - sampling: during a burst a specific request may be missing when you search for it
  - PII in log properties or span tags lands in `customDimensions`, kept for the retention period
  - cost grows with traffic and log volume (Debug level in production, or EF SQL logging)

## Day 4 Piece 7: Configuration and IOptions

- Added:
  - `JwtOptions` is now a `sealed record` with `TimeSpan AccessTokenLifetime` / `RefreshTokenLifetime` (`"00:15:00"` / `"7.00:00:00"` in `appsettings.json`) instead of `int AccessTokenMinutes` / `RefreshTokenDays`
  - `JwtOptionsValidator`: both lifetimes positive, and a new rule that access must be shorter than refresh
  - `TokenService` (singleton) takes `IOptionsMonitor<JwtOptions>`: the lifetime is read on every call; issuer, audience and key once in the constructor
  - `RefreshTokenService` (scoped) takes `IOptionsSnapshot<JwtOptions>`
  - the bearer handler in `AddJwtAuth` keeps `IOptions<JwtOptions>`
  - C# 14 extension members: `ClaimsPrincipalExtensions` is an `extension(ClaimsPrincipal user)` block with a `UserId` property, replacing `GetUserId()` (6 callers updated)
  - `TestDoubles/FakeOptions.cs` (`FakeOptionsMonitor<T>` with a settable `CurrentValue`, `FakeOptionsSnapshot<T>`)
  - `OptionsLifetimeTests` (5), against the real `AddJwtAuth` registration: IOptions frozen vs monitor live, old scope's snapshot vs new scope's, `OnChange` fires, `TokenService` mints 900 s then 300 s without a restart, and an invalid reload makes `CurrentValue` throw
  - `ConfigurationPrecedenceTests` (5 cases): base → Development → env var, each later one wins, and `Jwt_X` (one underscore) is ignored
  - `Validate_AccessNotShorterThanRefresh_Fails` (`"7.00:00:00"` and `"15"`)
  - README: the new keys, where config comes from, and what reloads live
- Result: 218 tests green (up from 206), 100% line coverage (588/588), 99% branch.
- Learned: precedence is just order. `CreateBuilder` adds `appsettings.json`, then `appsettings.{Environment}.json`, then user-secrets (Development only), then env vars, and the last provider to set a key wins. An env var needs `__` for `:` because Linux names can't contain `:`. A single `_` is just part of the name, so it silently does nothing. In Key Vault the separator is `--`.
- Learned: pick the interface by the consumer's lifetime. `IOptions` is computed once and never changes. `IOptionsSnapshot` is scoped: one value per request, recomputed for the next one, so a singleton can't take it (captive dependency). `IOptionsMonitor` is a singleton that always has the latest value and can notify with `OnChange`. Reading `CurrentValue` into a field in the constructor turns it back into `IOptions`.
- Learned: not every setting should be live. The JwtBearer handler reads issuer, audience and key once at startup. If `TokenService` picked up a new issuer live, it would mint tokens its own validator rejects with 401. Only the lifetime is safe to change at runtime, because validation checks each token's own `exp`.
- Learned: `ValidateOnStart` only guards startup. The validator runs again every time a monitor or snapshot rebuilds the value, so a bad edit to `appsettings.json` while running doesn't stop the app: the next read throws `OptionsValidationException`.
- Learned: `TimeSpan` puts the unit in the type, but `"15"` parses as 15 **days**. The access < refresh rule catches that typo at startup.
- Learned: C# 14 extension blocks can declare properties, not just methods, so `user.UserId` reads like a real property. `net10.0` defaults to C# 14, so there was no csproj change.
- What would break this:
  - a bad lifetime saved to `appsettings.json` while running: logins return 500 until the file is fixed
  - changing issuer, audience or key in config needs a restart; the monitor ignores them on purpose
  - config mounted into containers or Kubernetes via symlink swaps doesn't always fire file-change events, so the reload never happens
  - a key renamed in code but not in config (or the reverse) binds nothing, and the defaults hide it, since they're the same 15 min / 7 days
  - `Jwt__X` set as an env var overrides `appsettings.json` everywhere, which is easy to forget when debugging "why isn't my change applied?"

## Day 5 Piece 1: Diagnose a slow endpoint using traces

- Added:
  - `GET /api/collections/{id}`: the collection with its quotes (`CollectionResponse`), in the order they were added (sorted by `AddedAt`, because the database returns owned items in no fixed order). Soft-deleted quotes are left out.
  - the `can-read-own-collection` policy: user id + `CollectionOwnerRequirement`, without the write scope. Reusing `can-edit-own-collection` would make a read-only token get 403 just for reading.
  - `QuoteResponse.From(Quote)` replaces the private `ToResponse` in `QuoteEndpoints`, so both endpoint files share one mapping
  - first, the deliberately naive version: a `foreach` over the items with `await GetByIdAsync` per item (the N+1). It was captured in `before.png`, then replaced.
  - the fix: `IQuoteRepository.GetByIdsAsync(ids)` = `AsNoTracking().Where(q => ids.Contains(q.Id))`, one query, then a dictionary by Id in the endpoint
  - tests: 5 integration tests for the GET (200 in added order with a soft-deleted quote skipped, 200 with a read-only token, 404, 403, 401), and `Get_Collection_LoadsQuotesInConstantQueries` in `TracingTests` (10 items, at most 3 database commands). All run on SQLite and SQL Server.
  - `submissions/day5/piece1-slow-endpoint/`: `seed.ps1` (a collection with 50 quotes; credentials read from user-secrets, never printed), the diagnosis `README.md`, `before.png` / `after.png` and `slow-endpoints.kql` (not run)
- Result: before the fix, the Aspire trace for collection 1 (50 quotes) had 53 spans (1 server + 52 sqlite), 88 ms, 70–87 ms on warm calls. After: 4 spans (1 + 3), 11.6 ms, 10–18 ms warm. The new test failed with "found 12" on the N+1 code and passes after the fix. 230 tests green, coverage 99% line and 99% branch (gate 80%).
- Learned: one EF span is one database round trip. N+1 looks like a staircase of identical short bars under the server span, and opening one shows the same `SELECT ... WHERE Id = @p` every time.
- Learned: local SQLite hides N+1, because each query takes under 1 ms, so 52 queries were still only about 80 ms. The span count is the evidence, not the milliseconds. In production, 1–5 ms of network per round trip makes it 50–250 ms, and it grows with every item.
- Learned: EF 10 translates `ids.Contains(q.Id)` to `IN (@ids1, @ids2, ...)`, one parameter per value (padded so query plans can be reused), not a single JSON parameter.
- Learned: counting spans in a test isn't as simple as filtering by TraceId. Every live test host (the parent factory, and tests running in parallel) has its own EF instrumentation on the same process-wide events, so each SQL command got duplicate EF spans nested under ours, with the same TraceId. My first count was 24 instead of 12, and the test was flaky. Counting only the outermost EF span per command gives the real number of round trips.
- Learned: I proved each new test catches what it claims. I temporarily put the N+1 loop back (the span test went red with 12) and switched the GET to `can-edit-own-collection` (the read-only test went red with 403), then restored both.
- What would break this:
  - a list bigger than the parameter limit (SQL Server allows 2100 parameters per command). Collections cap at 50 items, but reusing `GetByIdsAsync` for an unbounded list would fail.
  - soft-deleted quotes silently disappear from a collection; the caller gets no hint that something was removed
  - the collection is still loaded twice (owner check + endpoint). It's a fixed extra query, not an N+1, and it's left as a possible further improvement.
  - sampling: App Insights stamped the after trace with `microsoft.sample_rate = 25`, so the exact slow request you want to look at may never be exported
  - the span-count test depends on the beta EF instrumentation's source name. If an upgrade renames it, the count becomes 0, so the test asserts 1 to 3, not just "at most 3", and fails instead of passing for nothing.

## Day 5 Piece 2: Container image from `dotnet publish` (no Dockerfile)

- Added:
  - container properties in `QuotesApi.csproj`: `ContainerRepository` `quotes-api`, `ContainerImageTag` `0.1.0`, `ContainerBaseImage` `mcr.microsoft.com/dotnet/aspnet:10.0-alpine`. The exercise said `ContainerImageName`, but SDK 10.0.404 warns it's obsolete (CONTAINER003), so I switched.
  - `/health`: `AddHealthChecks().AddDbContextCheck<QuoteDbContext>()` + `MapHealthChecks("/health").AllowAnonymous()`, package `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` 10.0.16 (no vulnerable packages)
  - test `Get_Health_Anonymous_Returns200Healthy` (`HealthEndpointTests`, SQLite and SQL Server). Without `.AllowAnonymous()` it fails with 401, which I checked.
- Result: `quotes-api:0.1.0`, 78.7 MB compressed / 267 MB on disk, user 1654 (`app`), port 8080, entrypoint `dotnet /app/QuotesApi.dll`. `docker run -p 8080:8080 -e Jwt__Key=<key> -e ConnectionStrings__Quotes="Data Source=/tmp/quotes.db"`: `/health` gives 200 `Healthy`, `GET /api/quotes` gives 200 `[]`, an anonymous `POST /api/quotes` gives 401. 232 tests green, coverage 100% line and 99% branch (gate 80%).
- Learned: no Dockerfile is needed for a normal ASP.NET app. The SDK pulls the base image, adds the publish output as a layer and writes the config (entrypoint, port 8080 via `ASPNETCORE_HTTP_PORTS`, non-root user).
- Learned: the RID must match the base image. Alpine is musl, so `--os linux-musl`. With `--os linux`, the SDK built the image on Alpine without any warning, and it crashed on start with `DllNotFoundException: e_sqlite3`, because the glibc native SQLite can't load on musl.
- Learned: the SDK image runs as the non-root `app` user and `/app` is owned by root, so the default `Data Source=quotes.db` fails with `SQLite Error 14: unable to open database file`. A writable path (`/tmp`, or a volume) fixes it.
- Learned: a container runs as Production, which means no user-secrets and no Development seeding. Required config comes from env vars, and `Jwt__Key` becomes `Jwt:Key`. `ValidateOnStart` makes a missing key crash the container immediately, which is better than failing on the first login.
- Learned: `/health` with a DB check proves migrations ran and the database answers, not just that the process is up. It must be anonymous, because the fallback policy would 401 every probe.
- What would break this:
  - no `Jwt__Key`: the container exits on start. The error says "Set it with dotnet user-secrets", which is the wrong hint inside a container.
  - an unwritable DB path: exits on start with SQLite Error 14
  - a glibc build (`--os linux`) on Alpine: `e_sqlite3` doesn't load, and the SDK doesn't warn
  - a new endpoint without `.AllowAnonymous()` falls under the fallback policy and returns 401
  - `/tmp/quotes.db` lives in the container's writable layer, so `docker rm` loses all data. That needs a volume or SQL Server.
  - Data Protection keys are also kept only in the container (warning in the logs), and nobody can log in because the seeder runs only in Development
  - `-e Jwt__Key=...` is visible in `docker inspect`; in Azure it should be a Container Apps secret or Key Vault

## Day 5 Piece 3: Azure Container Apps environment

- Added (Azure, no code change): `az extension add --name containerapp` (1.3.0b6), `az provider register --namespace Microsoft.App --wait`, then `az group create -n thinkschool-rg -l centralindia` and `az containerapp env create -n thinkschool-env -g thinkschool-rg -l centralindia`. The evidence is in [`submissions/day5/piece3-container-apps`](../../submissions/day5/piece3-container-apps).
- Result: `provisioningState` `Succeeded` after several minutes in `Waiting`. `environmentMode` is `WorkloadProfiles` with only the `Consumption` profile (the CLI's current default), plus a `defaultDomain` under `centralindia.azurecontainerapps.io`, one public `staticIp`, and logs going to the auto-created workspace `workspace-thinkschoolrgq9vl`.
- Learned: the environment holds what apps share (virtual network, ingress IP and domain, Log Analytics), so it's created once. Apps and revisions go on top of it. A revision is an immutable snapshot of an app's template, and traffic can be split between revisions for blue-green or canary.
- Learned: the flags for deploying `quotes-api` next: `--ingress external` for a public HTTPS endpoint, `--target-port 8080` because that's where the SDK image listens (`ASPNETCORE_HTTP_PORTS`), and `--scale-rule-*` (for example HTTP concurrency) with `--min-replicas` / `--max-replicas`.
- Learned: `env show` output carries the subscription ID (inside every resource ID), the workspace `customerId` and the creator's email in `systemData`, so I redacted them before committing.
- What would break this:
  - `Microsoft.App` not registered, or the `containerapp` extension missing: `env create` fails
  - region capacity or quota limits in centralindia
  - `--target-port` not 8080: the revision is unhealthy or ingress gives 502/504
  - committing the subscription ID or workspace keys unredacted

## Day 5 Piece 4: Deploy with azd

- Added:
  - azd 1.40.2 (`winget install microsoft.azd`). Then `azd init -e quotes-api-dev -l centralindia` at the repo root: "Use code in current directory", "Confirm and continue". It found three .NET projects, and I cut `azure.yaml` down to `quotes-api` (`project: ./quotes/quotes-api/QuotesApi`, `host: containerapp`, `language: dotnet`, port 8080).
  - `azd infra gen`: azd 1.40 keeps the infra in memory, so this wrote `infra/main.bicep`, `main.parameters.json` and `resources.bicep`
  - in `resources.bicep`: a `@secure()` `jwtKey` param stored as the Container Apps secret `jwt-key`, `Jwt__Key` taken from it with `secretRef`, and `ConnectionStrings__Quotes` = `Data Source=/tmp/quotes.db`. `jwtKey` is mapped from `${JWT_KEY}`, which I set with `azd env set` (48 random bytes, base64) into `.azure/` (git-ignored).
  - in `resources.bicep`: the generated environment module replaced by an `existing` reference to `thinkschool-env` in `thinkschool-rg`
  - in `QuotesApi.csproj`: `ContainerBaseImage` = `aspnet:10.0` (Ubuntu, glibc) when `ContainerRegistry` is set. Piece 2's local build keeps `aspnet:10.0-alpine`.
  - the evidence is in [`submissions/day5/piece4-azd-deploy`](../../submissions/day5/piece4-azd-deploy)
- Result: the first `azd up` failed at preflight with `MaxNumberOfRegionalEnvironmentsInSubExceeded`: only one Container Apps environment is allowed per region, and Central India has `thinkschool-env`. After the `existing` change, `azd provision --preview` showed only `Create: Container App`. The second `azd up` succeeded in 3 min 12 s. https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io: `/health` 200 `Healthy`, `GET /api/quotes` 200 `[]`, anonymous `POST` 401. Revision `quotes-api--azd-1796985987` (after a second `azd up`) is Running and Healthy, `provisioningState` is `Succeeded`, and the AcrPull role is on the app's managed identity.
- Learned: `azd up` = provision (Bicep) + publish (image to ACR) + deploy (new revision). `azure.yaml` says what to build, `infra/` where it runs, and `.azure/<env>/.env` holds the per-environment values that stay out of Git.
- Learned: with no Dockerfile, azd runs `dotnet publish -r linux-x64 -c Release /t:PublishContainer -p:ContainerRegistry=<acr>`, and the RID is hard-coded (`pkg/tools/dotnet/dotnet.go`). On our Alpine base that's the Piece 2 `e_sqlite3` crash again. A condition on the RID wouldn't work, because Piece 2's own `--os linux` build is also `linux-x64`, and a condition on `AZURE_ENV_NAME` wouldn't either, because azd doesn't pass its environment to that `dotnet publish`. `ContainerRegistry` is set only by azd's push to ACR. In .NET 10, `aspnet:10.0` is Ubuntu 24.04, not Debian.
- Learned: generated templates assume an empty subscription. A Bicep `existing` resource can point at another resource group in the same subscription and region without changing it, and `azd down` won't delete it.
- Learned: secrets go in as Container Apps secrets with `secretRef`. A plain env value is readable in the portal and in `az containerapp show`.
- What would break this:
  - `JWT_KEY` unset in the azd environment, or `Jwt__Key` not mapped: `ValidateOnStart` crashes the app on boot
  - an unwritable SQLite path: SQLite Error 14 on start
  - glibc-on-musl: if azd stops passing `-p:ContainerRegistry` or the conditional base image is removed, the `linux-x64` build lands on Alpine and `e_sqlite3` doesn't load
  - `/tmp` data resets on every new revision or restart, and with no seeded users nobody can log in
  - an ingress target port that isn't 8080: unhealthy revision, 502/504
  - a second Container Apps environment in a region that already has one: preflight fails
  - ACR Basic, Log Analytics and one always-on replica cost money until `azd down --purge`

## Day 5 Piece 5: Verify in App Insights with KQL

- Added:
  - in `infra/resources.bicep`: env var `ApplicationInsights__ConnectionString` = `monitoring.outputs.applicationInsightsConnectionString`, next to the existing `APPLICATIONINSIGHTS_CONNECTION_STRING`. No C# or test change: `TelemetryExtensions.AddTelemetry` already turns on `UseAzureMonitor` when that key is set.
  - `azd provision --preview` (only `quotes-api` really changed; Registry and App Insights "modify" lines were what-if noise), then `azd provision`: new revision `quotes-api--0000001`, Healthy, same image
  - [`submissions/day5/piece5-app-insights-kql`](../../submissions/day5/piece5-app-insights-kql): `traffic.ps1` (40 rounds of 5 calls), `endpoint-latency.kql` (saved as the function `EndpointLatency`, category ThinkSchool), `results.png`
- Result: `cloud_RoleName` = `quotes-api`, 107 rows. `GET /api/quotes/` p50 1.61 ms / p99 612.76 ms, `GET /health` 1.47 / 307.49, `POST /api/quotes/` (401) 0.74 / 35.77, unknown routes (401) under 24 ms p99.
- Learned: the bug was silent. azd's Bicep sets the standard `APPLICATIONINSIGHTS_CONNECTION_STRING`, but Day 4's guard reads `ApplicationInsights:ConnectionString` (from Key Vault, which isn't set up in Azure). The app started fine, and the exporter simply wasn't registered.
- Learned: request `name` is the route template (`GET /api/quotes/`, with the trailing slash), and unknown routes keep their raw path. With ~20 rows, p99 is the single slowest request, here the first call on a fresh revision.
- Learned: `Azure.Monitor.OpenTelemetry.AspNetCore` 1.5.0+ samples at 5 traces/s by default (`RateLimitedSampler`, CHANGELOG "Breaking Changes"). The script ran at ~10 req/s, so ~half were dropped, and `itemCount` stayed 1, so `count()` doesn't scale back up. `SamplingRatio = 1.0f` plus `TracesPerSecond = null` would keep all of them.
- What would break this:
  - an env var name mismatch on either side: no error, no telemetry
  - ingestion delay (minutes) and the default sampler: counts are low or partial
  - a new revision: `/tmp/quotes.db` reset and cold first requests inflating p99
  - `EndpointLatency` lives in `appi-nf2jrcycpza5w` only; a new azd environment or `azd down` loses it (the `.kql` file is the copy)
  - a route rename or template change: a new `name`, so `by name` splits the history

## Day 5 Piece 6: Polly resilience on HTTP calls

- Added:
  - `Microsoft.Extensions.Http.Resilience` 10.11.1 (Polly 8.4.2). `dotnet add` picked 11.1.0, which pulls 11.x `Microsoft.Extensions.*` packages, so I went back to the latest 10.x to match `net10.0`. The vulnerability check is clean.
  - `Extensions/ResilienceOptions.cs` + `ResilienceOptionsValidator.cs`, bound from a new `"Resilience"` section with `ValidateOnStart`: 3 retries from a 1 s base, breaker at 50% over 30 s (min 10 calls, 15 s break), 10 s total, 3 s per attempt
  - `Extensions/ResilienceExtensions.cs`: `AddResilientHttpClients` registers the named client `entra-oidc` with `AddResilienceHandler("default", ...)`: total timeout → retry (exponential, jitter, `OnRetry` warning) → circuit breaker (`OnOpened` error, `OnClosed` info) → attempt timeout
  - `Program.cs` calls it after `AddTelemetry`. In `AuthExtensions.cs`, the Entra bearer sets `Backchannel = factory.CreateClient("entra-oidc")`. The Local scheme and the validation parameters are unchanged.
  - `Quotes.Tests.Unit/Extensions/ResilienceExtensionsTests.cs` (3 tests) with `TestDoubles/SequenceHandler` (fake network) and `TestDoubles/TestOutputLoggerProvider` (log capture + test output)
- Result: 503, 503, 200 gives 3 calls and `Retry 1/2 for entra-oidc ... HTTP 503`. Always 503 gives 4 calls, 3 retries, and the final 503 returned. The Entra `Backchannel` retries too. 235/235 green, line coverage 98.8%.
- Learned: Polly runs the first strategy added as the outermost. The lesson's `.AddRetry().AddCircuitBreaker().AddTimeout()` makes the timeout per attempt, so for a 10 s total I put a timeout first and a per-attempt timeout last (the `AddStandardResilienceHandler` layout).
- Learned: the circuit breaker's default `MinimumThroughput` is 100 calls per sampling window. A metadata endpoint never gets there, so the breaker would never open. Hence 10.
- Learned: JwtBearer (release/10.0 source) builds its own backchannel only when `Backchannel` is null, and its `HttpDocumentRetriever` uses it for both the metadata and the JWKS. When I set it, `BackchannelTimeout` (1 min) and the 10 MB cap are not applied, so `HttpClient`'s 100 s default remains and our 10 s total is the real limit.
- Learned: jitter is visible. Retry 2 waited 3 ms after retry 1's 12.6 ms, because the delay grows only on average. After the last retry Polly's own telemetry logs the failed attempt at Error.
- What would break this:
  - retrying a non-idempotent POST: the same write up to 4 times (this client only does GETs)
  - an open breaker blocks every Entra login for 15 s, even if Entra recovers sooner
  - retries multiply load on a struggling dependency (up to 4 calls per request)
  - jitter makes retry timings look random in logs, which hides patterns
  - removing the 10 s total timeout: a hung Entra call waits `HttpClient`'s 100 s

## Day 5 Piece 7: Smoke-test the deployed API on Azure SQL

- Added:
  - `Program.cs`: `UserSeeder` runs when `SeedUser:Email` is set instead of only in Development. Azure runs as Production, and tests run as `Testing` without user-secrets, so they still don't seed. It never resets an existing user's password.
  - `InfrastructureExtensions.cs`: `UseSqlServer(..., sql => sql.EnableRetryOnFailure())`. Safe because the code has no explicit transactions.
  - `infra/resources.bicep`, Azure SQL: `Microsoft.Sql/servers` (TLS 1.2, Entra-only, me as admin via `principalId`), firewall rule `AllowAzureServices` (0.0.0.0–0.0.0.0), database `quotes` (Basic). Env vars `Database__Provider=SqlServer` and a passwordless `ConnectionStrings__Quotes` (`Authentication=Active Directory Managed Identity;User Id=<identity client id>`). Outputs `AZURE_SQL_SERVER_NAME`, `AZURE_SQL_SERVER_FQDN`, `AZURE_SQL_IDENTITY_NAME`.
  - `infra/resources.bicep`, Key Vault: `kv-nf2jrcycpza5w` (RBAC, soft delete 7 days, no purge protection), *Key Vault Secrets User* for the app identity, *Key Vault Secrets Officer* for me. The Container Apps secrets `jwt-key` and `seed-user-password` are Key Vault references (`keyVaultUrl` + `identity`), with `dependsOn: [kvSecretsUserApp]`. `Jwt__Key` and `SeedUser__Password` read them with `secretRef`. Outputs `AZURE_KEY_VAULT_NAME`, `AZURE_KEY_VAULT_ENDPOINT`.
  - `infra/main.bicep` + `main.parameters.json`: only `seedUserEmail` (from `${SEED_USER_EMAIL}`). No secret is a Bicep param or an azd env value.
  - Once, by hand: `az keyvault secret set --vault-name kv-nf2jrcycpza5w --name jwt-key|seed-user-password --value … -o none`, and in Query editor `CREATE USER [id-quotesApi-nf2jrcycpza5w] FROM EXTERNAL PROVIDER; ALTER ROLE db_owner ADD MEMBER [...]`
- Result: 235/235 tests green with Docker running (the 34 SQL Server tests use Testcontainers and fail without it), coverage 98.8% line / 90.1% branch (gate 80%), no vulnerable packages. Revision `quotes-api--azd-1797052720` logged `Seeded login user admin@quotes.test.` in Production. On the live URL: `/health` 200, then login, POST/GET quotes, collections create/add/get/remove, DELETE quote, refresh and logout all succeeded. After `az containerapp revision restart`, `GET /api/quotes` still returned the quote created before it (`id 2`), so data survives restarts; with `/tmp` SQLite it would have been `[]`. `azd provision --preview` shows both secrets as Key Vault references and asks for no secret values.
- Learned: Azure SQL fixes persistence, not seeding. Migrations create empty tables, so a login user still has to be created once; after that it survives restarts.
- Learned: with Entra-only auth, the app's identity needs a contained database user, created by an Entra admin with T-SQL. Bicep can make me the admin but can't create users inside the database. `sys.database_principals` shows it as `EXTERNAL_USER`.
- Learned: azd's preflight flagged the rule name `AllowAllWindowsAzureIps` for the reserved word "WINDOWS". What means "Allow Azure services" is the 0.0.0.0 range, not the name, so I renamed it.
- Learned: `azd provision` changes infra and env vars, and `azd deploy` ships a new image; the URL is the same for both. Between them, the old image ran against the new settings and failed until the database user existed.
- Learned: the portal never shows table rows; data is only visible through Query editor. The firewall blocked my laptop again after I removed my IP rule, which is the trade-off. The query also showed the deleted Seneca quote with `IsDeleted = 1`: soft delete plus EF's `HasQueryFilter` hides it from the API, not from SQL.
- Learned: order matters. The vault and roles go first, then the secret values, then the switch. If you switch first, the revision can't fetch its secrets and won't start. Bicep only infers the dependency on the vault (its URL is used), not on the role assignment, hence the explicit `dependsOn`.
- Learned: `az keyvault secret set` prints the secret value by default; `-o none` stops it. A versionless `keyVaultUrl` makes Container Apps follow the latest version.
- Learned: in Windows PowerShell 5.1, `Set-Content -Encoding utf8` writes a BOM, and azd refused the `.env` (`unexpected character "»"`). `[IO.File]::WriteAllLines(..., (New-Object Text.UTF8Encoding $false))` writes UTF-8 without one.
- Dev shortcuts on purpose: migrations on startup, so the app is `db_owner` (production: a migration bundle in the pipeline and read/write roles only); a seed user created at startup (email from Bicep, password from Key Vault); "Allow Azure services" instead of a private endpoint; me as admin instead of an Entra group.
- What would break this:
  - the identity's database user missing or dropped: `Login failed` on start, `/health` unhealthy
  - the `AllowAzureServices` rule removed: the app can't reach the server
  - the Entra admin removed: nobody can manage database users
  - more than one replica starting at once: both run `MigrateAsync` (`scaleMaxReplicas: 10`)
  - `azd down` deletes the server and every quote with it
  - DataProtection keys in the container: harmless for JWTs, but cookies or antiforgery would break on restart
  - the app identity's *Secrets User* role removed, or a secret deleted: the next revision can't fetch it and won't start
  - `azd down` without `--purge`: the vault stays soft-deleted for 7 days and blocks the same name on the next `azd up`
