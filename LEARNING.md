# Learning log: Week 1, backend foundations

One entry per piece, in my own words. The Quotes API pieces link to the detailed log in [`docs/quotes-api-LEARNING.md`](docs/quotes-api-LEARNING.md).

Source repos: [ShreyasNimase/thinkschool](https://github.com/ShreyasNimase/thinkschool) (Day 1 pieces 1–5) and [ShreyasNimase/Quotes](https://github.com/ShreyasNimase/Quotes) (Quotes API). Both are now imported into this repo.

## Day 1 Piece 1: Tools check

- Done: installed and checked .NET SDK 10, Node.js 24, Git, Angular CLI and Claude Code. Notes are in [`Day1/piece1-tools-check/notes.md`](submissions/day1/piece1-tools-check/notes.md).
- Learned: a version command (`dotnet --version`, `node --version`) is the quickest proof that a tool is installed and on PATH. Most "command not found" problems are a missing PATH entry or a terminal opened before the install.

## Day 1 Piece 2: Hello in two languages

- Done: hello world in C# ([`hello-cs`](submissions/day1/piece2-hello/hello-cs)) and TypeScript ([`hello-ts`](submissions/day1/piece2-hello/hello-ts)).
- Learned: Node 24 runs `.ts` files directly, but it only strips the types and doesn't check them. `const n: number = "x"` still runs. Only `npx tsc --noEmit` catches the error. In C#, the compiler refuses to build that code at all.

## Day 1 Piece 3: Stand up an ASP.NET Core 10 minimal API

- Done: the Quotes API, built in 7 stages: endpoints, validation, EF Core + SQLite, repository + DI, async + cancellation + logging, and a global error handler.
- Learned: see Stages 1–7 in [`docs/quotes-api-LEARNING.md`](docs/quotes-api-LEARNING.md). In short: 400 for caller mistakes and 500 for ours, migrations keep the schema in Git, endpoints depend on interfaces, and `Program.cs` stays short with extension methods.

## Day 1 Piece 4: Refactor a god-method controller

- Done: took an AI-generated `OrderController` with everything in one `Post` method and split it into controller, service and repository layers. I listed every smell first in [`REFACTOR_NOTES.md`](submissions/day1/piece4-god-controller/REFACTOR_NOTES.md), then wrote a failing integration test and CI before changing code.
- Learned: find and write down the bugs before refactoring (an off-by-one stock check, a null address, the quantity limit checked before merging lines). Empty `catch` blocks hide real failures, and one can even return 201 for an order that wasn't saved. Sync EF calls and a missing `CancellationToken` waste threads. A test that fails first proves the refactor fixed something.

## Day 1 Piece 5: Real AI-assisted work, not toys

- Done: used Claude Code to replace the coupon `switch` with a strategy pattern (`ICoupon` with one class per coupon), and Copilot for the tests. Reflection is in [`AI_REFLECTION.md`](submissions/day1/piece5-ai-assisted/AI_REFLECTION.md).
- Learned: a new coupon is now a new class, not an edit to the service. AI output needs checking: Copilot invented error messages, and its stock test hit the quantity limit first, so it never actually tested stock. Unit tests that build classes by hand can miss a missing DI registration, so one test should go through the real API.

## Day 1 Piece 6: Entities, value objects, aggregate roots

- Learned: an entity has an identity, a value object is equal by its values, and an aggregate root guards the rules for its whole group. Details are in the Quotes log, applied in piece 7.

## Day 1 Piece 7: Build a real aggregate

- Done: `Collection` aggregate in the Quotes API, with its rules inside the class, EF owned types, and `DomainException` mapped to 400. Details are in the Quotes log.

## Day 2 Piece 1: Dependency injection at depth

- Done: `IClock`, the three lifetimes (singleton clock, scoped repositories, transient validator) and the first integration test with a fake clock. Details are in the Quotes log.

## Day 2 Piece 2: async/await with cancellation through layers

- Done: checked that the token flows endpoint → repository → EF Core, client aborts now return 499, and a test cancels a request partway through and checks that nothing was saved. Details, including the four async traps, are in the Quotes log.

## Day 2 Piece 3: Domain tests

- Done: a separate `QuotesApi.Tests.Domain` project that tests `Collection`'s rules with no web host or database. `RemoveItem` now throws on a missing item. Details are in the Quotes log.

## Day 2 Piece 4: Rich Quote model

- Done: `Quote.Create` factory, `Text` that can't change after creation, and soft delete with a global query filter. Details are in the Quotes log.

## Day 2 Piece 5: JWT, OAuth 2, OIDC: what each is for

- Learned: JWT is a token format, OAuth 2 is delegation (access tokens for APIs), and OIDC is authentication on top of OAuth 2 (the `id_token`). For a SPA signing in with Entra ID, the API receives Entra's `access_token` and validates it against Entra's JWKS, never the `id_token` or the refresh token. Details are in the Quotes log.

## Day 2 Piece 6: JWT auth with my own issuer

- Done: `POST /api/auth/login`, BCrypt users, HS256 tokens from my own issuer, and POST/DELETE locked behind `RequireAuthorization()`. Details are in the Quotes log.

## Day 2 Piece 7: Refresh tokens with rotation and reuse detection

- Done: refresh tokens stored as SHA-256 hashes, rotated on every refresh, `POST /api/auth/refresh` and `/logout`, and reuse detection that revokes the whole token family and logs a `SECURITY` warning. 7 new tests, including `Refresh_ReusedToken_RevokesWholeChain`. Details are in the Quotes log.

## Day 3 Piece 1: Entra ID as a second identity provider

- Done: registered the API in Entra ID and added a second JwtBearer scheme (`Authority = https://login.microsoftonline.com/{tenant}/v2.0`), plus a policy scheme that picks my own JWT or Entra's by the token's `iss`. 4 new tests, run offline with a fake Entra key. A real token from `az account get-access-token` got `201 Created` from `POST /api/quotes`.
- Learned: Entra signs with a private key and publishes the public keys, so my API needs no Entra secret, only the tenant and client IDs. Reading `iss` before validation is safe because it only picks which handler validates. Details are in the Quotes log.

## Day 3 Piece 2: Authorization policies and claims

- Done: two policies on the Quotes API. `can-write-quotes` (claim-based: the token must carry the `quotes.write` scope) guards POST. `can-delete-own-quote` (a custom `QuoteOwnerRequirement` + `QuoteOwnerHandler` that gets `IQuoteRepository` from DI) guards DELETE. Quotes now store an `OwnerId`. 6 new authorization tests and 2 new Entra tests, including 403 cases for both policies.
- Learned: authentication is "who" (fails with 401) and authorization is "can they" (fails with 403). Endpoints should name a permission, not a role, so the rule lives in one place. Details are in the Quotes log.

## Day 3 Piece 3: Lockdown

- Done: a secure-by-default fallback policy (public endpoints opt out with `.AllowAnonymous()`), `can-edit-own-collection` (write scope + owner) on the collections endpoints with the owner taken from the token, a guard test that fails naming any mutating endpoint without a policy, and a GitHub Actions workflow that runs both Quotes test projects with no secrets. Details are in the Quotes log.

## Day 3 Piece 4: Unit tests with xUnit, FluentAssertions and NSubstitute

- Done: a new `Quotes.Tests.Unit` project with 69 test cases (46 methods), one test class per production class, named `Method_StateUnderTest_ExpectedBehavior`, AAA in every test and no shared setup. It covers `Quote.Create`, `User`, `RefreshToken`, `JwtOptions`, two new options validators (pulled out of `AuthExtensions` so they can be tested), `TokenService` with a fake clock, and refresh-token reuse detection. The whole suite runs in about 4 s, and CI runs it first.
- Learned: the testing pyramid is about speed and focus. Unit tests check one rule each in milliseconds, so many of them are cheap. The slower integration tests prove the pieces are wired together. A lambda inside DI setup can't be unit-tested, but a class can. Details are in the Quotes log.

## Day 3 Piece 6: Integration tests (WAF + in-memory SQLite)

- Done: a new `Quotes.Tests.Integration` project with a `QuotesApiFactory` (`WebApplicationFactory<Program>` subclass) that swaps only the database (in-memory SQLite) and `IClock` (a fake). 19 tests cover every quote, auth and collection endpoint (success and failure paths, 401 vs 403, ProblemDetails bodies) plus migrations and isolation. Each test gets its own factory, database and `HttpClient`, and the suite runs in about 8 s. CI runs it as its own step.
- Learned: an in-memory SQLite database lives only as long as its connection, so the factory keeps one open and gives every test its own. The fake clock has to start at the real current time, because JwtBearer checks `exp` against real time. Details are in the Quotes log.

## Day 3 Piece 7: SQL Server integration tests with Testcontainers

- Done: the API now supports SQL Server as well as SQLite (`Database:Provider`, default `Sqlite`), using `SqlServerQuoteDbContext` and its own migration set. `Quotes.Tests.Integration` runs its 19 tests twice: on in-memory SQLite and on a real SQL Server 2022 container started by Testcontainers. The container is shared by the run, and every test gets its own database. All 38 pass. CI runs SQLite, pulls the image, then runs SQL Server.
- Learned: SQL Server caught a real bug that SQLite hid. EF made `CollectionItem.QuoteId` (part of a composite key) an `IDENTITY` column, so adding any quote to a collection would have been a 500 in production. The fix is `ValueGeneratedNever()`. Migrations belong to one provider, and `dotnet ef` matches a design-time factory for a derived context to its base context too. Details are in the Quotes log.

## Day 4 Piece 1: CI with GitHub Actions

- Done: `.github/workflows/ci.yml` runs restore, build and test on every push and on PRs to `main`, uploads TRX and coverage artifacts, and fails on any red test or line coverage below 70% (it's 97.9%). `main` requires the `build-and-test` check. It replaces `quotes-api.yml`.
- Learned: CI reports, and branch protection enforces. Coverlet only records coverage; the 70% gate is a step I wrote myself. Details are in the Quotes log.

## Day 4 Piece 2: Coverage to 80%+ (auth)

- Done: covered every remaining branch with a test that guards a real rule (no deletions needed), and raised the CI gate from 70% to 80%. Merged coverage is 100% line (550/550), 99% branch. 184 tests, all green.
- Learned: the most useful uncovered branch was a bug. A validly signed Entra token with no `oid` got 400 "OwnerId is required" instead of 403, so the identity check now lives in the write policies. Details are in the Quotes log.

## Day 4 Piece 3: Logs, metrics, traces

- Done: the quiz (reading only, no code). A slow request at 11:42 where I need the slowest DB query in its chain calls for the distributed trace of that request.
- Learned: logs tell me what happened in one request, metrics answer "how many / how fast / p99", and traces show where the time went across spans. A correlation id ties all three together.

## Day 4 Piece 4: Serilog + correlation IDs

- Done: Serilog replaces the default logger. Levels per category live in config (`Microsoft.AspNetCore` at Warning, EF SQL shown only in Development), and middleware pushes a `CorrelationId` onto every log line of a request and returns it as `X-Correlation-ID`. 186 tests green, coverage still 100% line.
- Learned: name it `CorrelationId`, not `TraceId`, because Serilog already has a built-in W3C `TraceId`. Use `await next()` inside the `using`, and don't use a static logger, because tests start several hosts. Details are in the Quotes log.

## Day 4 Piece 5: OpenTelemetry tracing

- Done: OTel tracing with ASP.NET Core, EF Core and HttpClient instrumentation, a custom `refresh-token.rotate` span, and OTLP export to a local Aspire dashboard (only when `OpenTelemetry:OtlpEndpoint` is set). Logs now print `TraceId`/`SpanId`. 196 tests green, coverage still 100% line.
- Learned: `Activity` is .NET's span. The SDK only listens, so `StartActivity` returns null when nobody does (hence `?.`), and Serilog's `TraceId` equals the OTel one because both read `Activity.Current`. OTLP decouples the app from the viewer: any OTLP viewer works by changing only the compose file. Details are in the Quotes log.

## Day 4 Piece 6: Azure App Insights

- Done: the OTel pipeline also exports traces, metrics and logs to App Insights (`UseAzureMonitor`), with the connection string read from Key Vault through `DefaultAzureCredential`. Both are switched on only by config, so tests and CI never call Azure. Also a log search alert (avg `POST /api/quotes` > 500 ms over 5 min, by email) and the KQL for the slowest 10 requests. 206 tests green, coverage still 100% line.
- Learned: Serilog needs `writeToProviders: true` for logs to reach OTel. A Development test host reads user-secrets, which leaked test traffic to Azure until `TestAuth` blanked the keys. HttpClient tracing caught the exporter's own uploads until I filtered the ingestion host. A new resource can lag several minutes, and the distro samples bursts. Details are in the Quotes log.

## Day 4 Piece 7: Configuration and IOptions

- Done: `JwtOptions` is a record with `TimeSpan` lifetimes. The singleton `TokenService` uses `IOptionsMonitor` (the lifetime reloads live), the scoped `RefreshTokenService` uses `IOptionsSnapshot`, and the bearer handler keeps `IOptions`. A new validator rule: access must be shorter than refresh. C# 14 extension property `user.UserId`. Tests for precedence (base → env file → env var) and for each interface's reload behaviour. 218 tests green, coverage still 100% line.
- Learned: choose the options interface by the consumer's lifetime, and only make a setting live when nothing else depends on its old value. The issuer and key stay fixed because the validator reads them once. `ValidateOnStart` doesn't protect against a bad edit while running. Details are in the Quotes log.

## Day 5 Piece 1: Diagnose a slow endpoint using traces

- Done: added `GET /api/collections/{id}` (new `can-read-own-collection` policy), first as a deliberate N+1 that loaded each quote separately. The Aspire trace showed it: 53 spans, 52 of them sqlite, 88 ms. Then I fixed it with one `WHERE Id IN (...)` query: 4 spans, 12 ms. A span-count regression test failed on the N+1 code and passes after the fix. Evidence (screenshots, diagnosis, seed script, KQL) is in [`submissions/day5/piece1-slow-endpoint`](submissions/day5/piece1-slow-endpoint). 230 tests green.
- Learned: one EF span is one database round trip, so N+1 looks like a staircase of identical bars in the waterfall. Local SQLite hides the cost (under 1 ms per query), so the evidence is the span count, not the milliseconds. A test can count spans and keep it from coming back. Details are in the Quotes log.
- What would break this: a list larger than the database's parameter limit; soft-deleted quotes silently missing from the result; the collection is still loaded twice; sampling can drop the exact trace you want to look at.

## Day 5 Piece 2: Container image from `dotnet publish`

- Done: `dotnet publish --os linux-musl --arch x64 /t:PublishContainer` builds `quotes-api:0.1.0` on `aspnet:10.0-alpine` with no Dockerfile (78.7 MB compressed). Added an anonymous `/health` with an EF Core DB check, plus a regression test. Running it needs only `Jwt__Key` and a writable SQLite path; `/health` gives 200 Healthy, an anonymous POST gives 401, and the container runs as `app`. 232 tests green, coverage 100% line.
- Learned: the SDK turns the publish output into an image layer by itself. The RID must match the base image's C library (musl for Alpine), and the SDK doesn't check it. A container is Production with no user-secrets and a read-only `/app`, so config comes from env vars (`__` for `:`). Details are in the Quotes log.
- What would break this: no `Jwt__Key`; an unwritable DB path; glibc vs musl; a new endpoint hitting the fallback policy's 401; the database lost when the container is removed.

## Day 5 Piece 3: Azure Container Apps environment

- Done: installed the `containerapp` CLI extension, registered `Microsoft.App`, then created `thinkschool-rg` and `thinkschool-env` (Consumption) in centralindia. `env create` also made a Log Analytics workspace for the environment's logs. The commands and the redacted `env show` JSON are in [`submissions/day5/piece3-container-apps`](submissions/day5/piece3-container-apps). No app is deployed yet.
- Learned: the environment is the shared, long-lived boundary (network, one ingress IP and domain, logs). An app is one image plus scale rules on top of it, and a revision is an immutable snapshot of that app, so several can run side by side for blue-green or canary. Details are in the Quotes log.
- What would break this: `Microsoft.App` not registered or the extension missing; capacity or quota limits in the region; a `--target-port` that isn't 8080; committing the subscription ID or workspace keys.

## Day 5 Piece 4: Deploy with azd

- Done: `azd init` at the repo root (`azure.yaml` with only `quotes-api`), `azd infra gen` for Bicep in `infra/`, then `azd up` built the image, pushed it to ACR and deployed it to Container Apps. The live `/health` returns 200 Healthy. The `azure.yaml`, redacted output, URL and curls are in [`submissions/day5/piece4-azd-deploy`](submissions/day5/piece4-azd-deploy).
- Learned: azd publishes .NET containers with a hard-coded `-r linux-x64`, which brought back the Piece 2 glibc-on-Alpine crash. A conditional base image fixed it. The first `azd up` failed because the subscription allows one Container Apps environment per region, so the Bicep now reuses Piece 3's `thinkschool-env`. Details are in the Quotes log.
- What would break this: `Jwt__Key` not mapped; an unwritable SQLite path; glibc-on-musl; `/tmp` data lost on every revision; ingress port not 8080; ACR and Log Analytics costing money until `azd down --purge`.

## Day 5 Piece 5: Verify in App Insights with KQL

- Done: the deployed app sent nothing to App Insights. The Bicep set `APPLICATIONINSIGHTS_CONNECTION_STRING`, but the app reads `ApplicationInsights:ConnectionString`, so `UseAzureMonitor` never ran. I added `ApplicationInsights__ConnectionString` from the monitoring module's output, ran `azd provision`, sent 200 requests with a script, and saved the lesson's p50/p99 query as the function `EndpointLatency`. The evidence is in [`submissions/day5/piece5-app-insights-kql`](submissions/day5/piece5-app-insights-kql).
- Learned: `__` in an env var name becomes `:` in .NET config, and an env var azd sets is useless if my code reads another key. On a fresh revision, p99 is the cold first request (613 ms vs a 1.6 ms p50 for `GET /api/quotes`). The Azure Monitor distro samples at 5 traces/s by default, so App Insights kept 107 of ~200 requests. Details are in the Quotes log.
- What would break this: an env var name mismatch (silent: no error, no telemetry); ingestion delay and sampling skewing counts; a new revision resetting `/tmp` and adding cold starts; the saved function living only in this App Insights resource; a route rename splitting the `by name` grouping.

## Day 5 Piece 6: Polly resilience on HTTP calls

- Done: the Entra JwtBearer handler's metadata and JWKS download now goes through the named client `entra-oidc`, with a `Microsoft.Extensions.Http.Resilience` pipeline: 10 s total timeout, 3 jittered exponential retries, a circuit breaker (50% over 30 s) and a 3 s per-attempt timeout. Every retry is logged. A test forces 503, 503, 200 and shows the retry logs. The code is in [`ResilienceExtensions.cs`](src/QuotesApi/Extensions/ResilienceExtensions.cs) and [`ResilienceExtensionsTests.cs`](tests/Quotes.Tests.Unit/Extensions/ResilienceExtensionsTests.cs).
- Learned: strategy order decides what a timeout means. Polly runs the first one added as the outermost, so the total timeout goes first and the per-attempt timeout last. The breaker's default minimum of 100 calls would never trip on a metadata endpoint. Details are in the Quotes log.
- What would break this: a retried non-idempotent POST; an open breaker blocking Entra logins for 15 s; retries adding load to a struggling dependency; jitter hiding patterns in logs; removing the 10 s total, which leaves `HttpClient`'s 100 s.

## Day 5 Piece 7: Smoke-test the deployed API on Azure SQL

- Done: the live app kept data in SQLite at `/tmp` (lost on every restart) and had no login user, because `UserSeeder` ran only in Development. Now data is in Azure SQL (Basic, `sql-nf2jrcycpza5w`/`quotes`) in `rg-quotes-api-dev`, with Entra-only auth: the app connects as its managed identity, and no SQL password exists. `Jwt__Key` and the seed password are Key Vault references in `kv-nf2jrcycpza5w`, read by Container Apps with the same identity, so no secret is in Bicep, azd or Git. The seeder runs when `SeedUser:Email` is set, and SQL Server calls retry transient errors. Every endpoint passed a smoke test on the live URL, and a quote survived a revision restart. 235 tests green, coverage 98.8% line.
- Learned: a new database is empty even with migrations, so persistence and seeding are separate problems. A database user for an identity can't come from Bicep; an Entra admin creates it with T-SQL. The URL stays the same across provision and deploy, because only the revision changes. Details are in the Quotes log.
- What would break this: the identity missing from the database (login failed on start); the firewall rule removed; the Entra admin removed; `azd down` deleting the database with all data; migrations racing across replicas; the identity's vault role removed (the revision won't start).
