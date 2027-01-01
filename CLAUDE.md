# CLAUDE.md

Instructions for AI coding agents working in this repo. Follow these rules by default. If a rule conflicts with a direct request from me, tell me and ask before proceeding.

## Project overview

- Week 3 adds an Angular 21 frontend in `frontend/quotes-web/` that consumes this API. The "Frontend (Angular)" section below applies there; the C# sections apply to the API.
- ASP.NET Core 10 minimal API (Quotes API) with EF Core. SDK pinned in `global.json`.
- Aggregates: `Quote`, `Collection` (with `CollectionItem` value object). Also `User` and `RefreshToken`.
- Outbox (`Messaging/OutboxRelay.cs`): a delete saves an `OutboxMessages` row in the same transaction, and the relay publishes it every 5 seconds. See "Outbox" in `docs/quotes-api.md`.
- Background job (`BackgroundJobs/`): a deleted quote's id goes on an in-memory `Channel`, and `QuoteCleanupService` removes it from collections. See "Background job" in `docs/quotes-api.md`.
- Service Bus (`Messaging/`): used instead of the `Channel` only when `ServiceBus:Namespace` is set. The relay publishes `QuoteDeleted` to the topic `quote-events`; `cleanup` (two competing workers) and `audit` consume it. The deployed app uses it. See "Service Bus" in `docs/quotes-api.md`.
- Cache (`Caching/QuoteListCache.cs`): only the public quote list, pages 1 to 10 without a search. It is shared by all callers, so never cache per-user data such as `GET /api/quotes/mine` in it. See "Cache" in `docs/quotes-api.md`.
- Auth: self-issued HS256 JWT with rotating refresh tokens (in an `HttpOnly` cookie), plus Entra ID as a second issuer.
- Data: SQLite locally (default), SQL Server / Azure SQL in Azure. `Database:Provider` picks one.
- The API is deployed to Azure Container Apps with `azd`. The Angular app is on Azure Static Web Apps, and `/api` goes through a proxy Function (`src/QuotesProxy`) with a managed identity. The proxy forwards only the routes in `ProxyFunctions.cs`, so a new API route needs one there too. Image is built from the csproj (no Dockerfile). Telemetry via OpenTelemetry, Serilog and Application Insights. Polly resilience on the Entra metadata call.
- This is a learning repo (ThinkSchool, built piece by piece). Mentor-review material lives in `submissions/`.
- Layout:
  - `src/QuotesApi` API production code
  - `src/QuotesProxy` Azure Function between the Static Web App and the API
  - `frontend/quotes-web/` Angular app
  - `tests/` tests (`Domain`, `Unit`, `Integration`, `E2E`, plus `Shared/` helpers)
  - `docs/` documentation and ADRs (`docs/adr/`)
  - `requests/` `.http` files
  - `infra/`, `azure.yaml` Bicep and `azd` config
  - `ops/` local trace dashboard compose file
  - `.github/workflows/` CI and the web deploy
  - `submissions/` exercise evidence, frozen. It has its own `Directory.Build.props` that opts out of the build rules. Don't edit it unless I ask.

## Commands

Run these before saying work is done:

```
dotnet restore QuotesApi.slnx
dotnet build QuotesApi.slnx --no-restore
dotnet test QuotesApi.slnx --no-build --filter "Category!=E2E"
```

- The build treats warnings as errors and runs the `.editorconfig` style rules. A warning fails the build.
- The SQL Server integration tests use Testcontainers and need Docker running. Without Docker: `dotnet test tests/Quotes.Tests.Integration --filter "Db!=SqlServer"`. Say so if you skipped them.
- E2E tests are skipped unless `QUOTES_E2E_BASE_URL` is set. CI excludes them.
- Run the app: `dotnet run --project src/QuotesApi` (listens on `http://localhost:5011`). It needs `Jwt:Key` in user-secrets; see the README.
- Coverage, same as CI: `dotnet test QuotesApi.slnx --filter "Category!=E2E" --collect:"XPlat Code Coverage" --settings coverlet.runsettings`. CI fails under 80% line coverage overall, and under 80% for `QuotesApi.Auth` alone.
- Never claim something works unless you ran it. If you couldn't run it, say so.

Frontend, from `frontend/quotes-web/` (needs Node `^20.19`, `^22.12` or `^24`):

```
npm ci
npm run build
npm test -- --watch=false
npm start
```

`npm start` serves `http://localhost:4200` and needs the API running on `http://localhost:5011`.

- On Windows, run `npm test` from a path with an uppercase drive letter (`C:\...`). With `c:\...` every suite fails with "Vitest failed to find the runner". Don't pass a glob to `--include`.
- A build run while `npm start` is running can stall. Stop `npm start` first, or build with `NG_BUILD_CACHE=0` and a separate `--output-path`. Don't kill the user's dev server.
- A running `dotnet run` locks `QuotesApi.exe` and fails the .NET build (MSB3021). Ask me to stop it, or build and test a copy of the repo. A `--no-build` test run after a failed build tests the old code, so don't count it.

## How to work

1. Read the relevant code before changing it. Follow existing patterns and naming.
2. Make the smallest change that solves the problem. No unrelated refactors, renames or reformatting.
3. Don't add libraries or abstractions without asking. Prefer what is already in the project.
4. For anything non-trivial, state your plan in a few lines first, then implement.
5. Explain what changed and why. Don't ship code you can't explain.
6. If requirements are unclear, ask one focused question instead of guessing.
7. Backend: I write the code to learn. You may edit, but explain why and get my approval before each change.
8. Frontend (`frontend/`): Week 3 is about directing and verifying an agent, so you write the code. Show the plan first and wait for my approval, build only what was approved, then explain each file. Ask again before anything outside the plan.
9. Read the real endpoint and DTO code before writing any client model. Never guess a route, field name, limit or status code. If the frontend needs a backend change (e.g. CORS), stop and ask.
10. Comments (all code, C# and Angular): add one only when it is really important and necessary, such as a non-obvious reason, a security constraint or a limit that must match elsewhere. Keep it to one short line. Never describe what the code already says, and no comment blocks.

## Code standards (C#)

- Nullable reference types on. No `!` null-forgiving without a comment explaining why.
- Naming: `PascalCase` for types and members, `camelCase` for locals and parameters, `_camelCase` for private fields, `I` prefix for interfaces.
- Every async method that does I/O takes a `CancellationToken` as its last parameter and passes it down to EF Core, `HttpClient` and `Task.Delay`.
- Never use `.Result`, `.Wait()` or `Task.Run` inside async code.
- Use constructor injection. No `new HttpClient()` in methods and no service locator. Use `AddHttpClient`. The exception is a hosted service, which creates a DI scope per job and resolves scoped services from it.
- Use the correct DI lifetime: Singleton for stateless cross-cutting services (e.g. `IClock`), Scoped for `DbContext` and repositories, Transient for lightweight stateless services.
- Use `IClock`, not `DateTime.UtcNow` or `DateTimeOffset.UtcNow`, so tests can fix time. `SystemClock` is the only place allowed to read the real clock.
- Keep `Program.cs` thin. Put wiring in extension methods such as `AddInfrastructure()`, `AddJwtAuth()` and `MapQuoteEndpoints()` (in `Extensions/` and `Endpoints/`).
- Prefer small methods and early returns. Don't leave commented-out code or unused usings.
- Give `int` id route parameters a route constraint (`"/{id:int}"`), so a bad value is a 404, not a binding error.
- NuGet versions live only in `Directory.Packages.props` (central package management). Project files say which package, never which version. Pin exact versions, no floating ones (`10.0.*`).

## Architecture and domain

- Business rules live in the domain model (`Models/`), not in endpoints or repositories.
- Mutate aggregates only through the aggregate root (e.g. `collection.AddItem(quoteId, clock.UtcNow)`), never by touching child collections directly.
- Aggregates enforce their own invariants. They throw `DomainException` (or return a domain error, as `Quote` does) when broken. `GlobalExceptionHandler` turns `DomainException` into a 400 `ProblemDetails`, or a 400 `ValidationProblemDetails` when it carries a `Field` (bad input, like the collection name). `QuoteResult` carries a `Field` the same way.
- Value objects are immutable (`CollectionItem` is a record).
- Paged lists need a stable order set in the query before `Skip`/`Take`. `GET /api/quotes` sorts by `Id` descending (newest first).
- Repositories hide EF Core from the domain. Endpoints don't use `DbContext` directly.
- Errors return `ProblemDetails`; validation errors return `ValidationProblemDetails` (`Results.ValidationProblem`). Never return raw exception messages.

## Background work

- Write an outbox row in the same `SaveChangesAsync` as the change. Only `OutboxRelay` publishes or queues.
- A publisher must throw when it fails: the relay marks a row sent when nothing was thrown.
- Register the relay last: hosted services stop in reverse order, so it stops before the queue closes.
- Jobs use the worker's own token, never `stoppingToken`, so queued jobs can finish at shutdown.
- The 20 second drain limit must stay under the host's and Container Apps' 30 second shutdown timeout.
- Catch and log job errors: an unhandled exception in a `BackgroundService` stops the app.
- Jobs must be safe to run twice.
- Don't dispose the worker's token source: `StopAsync` can run after `Dispose`.

### Service Bus

- Keep `MessageId` the same for the same event (`quote-deleted-{id}`): the dedupe depends on it.
- Save the `ProcessedMessages` row and the handler's changes in one `SaveChangesAsync`. Its key is `Subscription` + `MessageId`.
- Dead-letter a message that can never succeed; abandon one that might.
- Sign in with `DefaultAzureCredential`. No connection strings or keys.
- Never set the deployed app's namespace locally: a local API would take its messages and clean the wrong database.
- The namespace and the app identity's two roles are created by hand, not by Bicep.

## Database (EF Core)

- Two providers means two migration sets, each with its own snapshot:
  - SQLite: `QuoteDbContext`, in `Migrations/`
  - SQL Server: `SqlServerQuoteDbContext`, in `Migrations/SqlServer/`
- A schema change needs a migration for both:
  ```
  dotnet ef migrations add <Name> --context QuoteDbContext
  dotnet ef migrations add <Name> --context SqlServerQuoteDbContext --output-dir Migrations/SqlServer
  ```
- Never edit an applied migration; add a new one. Name migrations clearly (e.g. `AddRefreshTokenFamilyId`).
- Don't hand-edit generated snapshot files.
- Use `AsNoTracking()` for read-only queries. Watch for N+1 queries.
- The app calls `MigrateAsync()` at startup, so a new migration is applied on the next run.

## Security

- **Never commit secrets**: passwords, API keys, JWT signing keys, connection strings, tokens. Use `dotnet user-secrets` locally and Key Vault in Azure.
- Don't hardcode credentials in code, docs, `.http` files or tests. Use placeholders such as `<your-password>`. (Entra tenant and client IDs in `appsettings.json` are public identifiers, not secrets.)
- Hash passwords with BCrypt. Never roll your own crypto.
- Authorization uses policies, not hardcoded roles. Policy names and scopes are constants in `Auth/Policies.cs`: `can-write-quotes`, `can-delete-own-quote`, `can-edit-own-collection`, `can-read-own-collection`, `can-list-own-collections`. Endpoints use the constants, not raw strings.
- Secure by default: a fallback policy requires authentication on every endpoint. Anything public (like `/health`) must say `.AllowAnonymous()` explicitly. `EndpointPolicyGuardTests` guards this.
- Never log passwords, tokens or personal data.
- The refresh token travels only in the `quotes_refresh` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/api/auth`), never in a response body. Refresh and logout require the `X-Quotes-Auth` header. Both names must match in the API, the proxy and the Angular app.
- The proxy's HTTP client is shared by all users, so it must never store cookies (`UseCookies = false`).
- Don't run commands that modify live Azure resources (`az ... create/set/delete`, `azd up`, `azd provision`, `azd deploy`, Key Vault writes) unless I explicitly ask. Show the command and wait. When I do ask, use the names from the lesson verbatim.

## Logging and observability

- Use structured logging: `logger.LogInformation("Created quote {QuoteId}", id)`. Never string interpolation in log messages.
- Every request carries a `CorrelationId` (also returned as the `X-Correlation-ID` header) and the W3C `TraceId`/`SpanId`. Both appear in the Serilog console template. Don't add a custom property named `TraceId`: Serilog already provides one.
- For significant operations not covered by automatic instrumentation, add a span using the shared `ActivitySource` in `TelemetryExtensions`. Don't create a new source per class.
- Log levels (in `appsettings.json`): your own code at `Information`; `Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore` at `Warning`.

## Testing

- Follow the pyramid in spirit: many domain and unit tests, fewer integration tests, very few E2E tests. The repo is heavier on integration tests than a classic pyramid; see `docs/testing-strategy.md`.
- Stack: xUnit everywhere. FluentAssertions in Unit, Integration and E2E (the Domain project uses plain xUnit asserts). NSubstitute in Unit only.
- Integration tests boot the real app with `WebApplicationFactory` (`SqliteQuotesApiFactory` or `SqlServerQuotesApiFactory`). Each test creates its own factory, so each gets a fresh database. `IClock` is swapped for `FakeClock`.
- The background worker runs during integration tests, so `SqliteQuotesApiFactory` uses a database file; don't go back to one shared connection. To wait for jobs, stop the worker (it drains) instead of polling.
- The outbox relay also runs in integration tests. A test that depends on outbox rows calls `StopOutboxRelayAsync()`, then `DispatchOutboxOnceAsync()`.
- Every test factory must set `ServiceBus:Namespace` to an empty string (`QuotesApiFactory` and `TestAuth` do). `TestAuth` runs as `Development` and loads user-secrets, so without it tests send real messages.
- After changing background work, run the full suite several times: timing failures don't show on every run.
- Tag tests that need a provider with `[Trait("Db", "Sqlite")]` or `[Trait("Db", "SqlServer")]`, and E2E with `[Trait("Category", "E2E")]`.
- Name new tests `Method_StateUnderTest_ExpectedBehavior`. Use Arrange / Act / Assert. Some older tests use other names; don't rename them.
- Be explicit in each test. No hidden setup methods. The one shared fixture is the SQL Server container (`SqlServerContainerFixture`). Use `[Theory]` with `[InlineData]` for parameterized cases.
- Run a new test before the fix and see it fail for the right reason, then fix and run it again.
- Integration tests run as `Testing`, `dotnet run` as `Development`, and some responses differ (bad route values and binding errors). When a status code matters, check the running API too.
- An anonymous request to a path that matches no route gets 401 (fallback policy), not 404. Test a 404 for an unknown route with a signed-in client.
- Every bug fix gets a test that fails before the fix and passes after.
- Don't write tests only to raise coverage. Test behavior that could really regress.
- Never delete or weaken a failing test to make the build pass. Fix the cause or ask me.

## Frontend (Angular)

### Structure
Create a folder only when its first file exists.

```
frontend/quotes-web/
├── proxy.conf.json          dev only: /api -> http://localhost:5011
└── src/app/
    ├── app.ts, app.config.ts, app.routes.ts
    ├── core/                app-wide singletons: auth/ (auth, auth-guard, auth-lock, return-url, token-email), interceptors/, errors/
    ├── shared/              reusable presentational pieces: ui/
    └── features/
        ├── auth/
        │   └── login/
        └── quotes/
            ├── data/        quote.model.ts, quotes-api.ts, quotes-store.ts, collection.model.ts, collections-api.ts,
            │                collection-error.ts, collection-name.ts, added-ago.ts, parse-id.ts, parse-utc.ts
            ├── quote-hero/          banner on the home page
            ├── quote-list/          /  (public, eager)
            ├── quote-detail/        /quotes/:quoteId (public, lazy)
            ├── quote-new/           /quotes/new (sign-in, lazy)
            ├── quote-form/          reactive forms (the standard)
            ├── add-to-collection/   panel on the quote page
            ├── collection-list/     /collections (sign-in, lazy)
            ├── collection-new/      /collections/new (sign-in, lazy)
            └── collection-detail/   /collections/:collectionId (sign-in, lazy)
```

- `features/` may import from `core/` and `shared/`, never from another feature. `shared/` imports no feature.

### Angular standards
- Angular 21, standalone only (no NgModules), zoneless. Never add `zone.js`.
- Pin the major version: use `@angular/cli@21`, not the latest. Commit `package-lock.json`.
- State: `signal()` for state, `computed()` for derived values, `effect()` only for side effects outside Angular (title, storage, logging), never to copy one signal into another.
- Store signals are private and exposed with `asReadonly()`. Components change state only through store methods.
- Templates: `@if`, `@for` (with `track` on a stable id), `@switch`. No `*ngIf` / `*ngFor`.
- Use `inject()`, not constructor injection.
- TypeScript strict. No `any`, no `!` without a comment.
- Feature HTTP lives in services under `data/`, auth calls in `core/auth/`, never in components. Cancel or ignore stale requests.
- Follow the CLI file naming (`quote-list.ts`, no `.component` suffix).

### Routing
- Only the list (home) is eager. Every other page uses `loadComponent`. Never import a lazily routed component by value in an eagerly loaded file: it goes back into the main bundle with no error. After a routing change, check the lazy chunk list in `npm run build`.
- Order routes: static (`quotes/new`, `collections/new`) above param (`quotes/:quoteId`, `collections/:collectionId`), and `**` last.
- Guards are functional (`CanActivateFn`) and live in `core/auth/`. They only decide what the user sees; the API still enforces access. Redirect to `/login?returnUrl=`, and validate `returnUrl` with `safeReturnUrl`.
- Bind route params with `withComponentInputBinding()`. A param is a string and user input: validate it before any request (`parseId`), and show a friendly message for a bad value.
- State that must survive navigation goes in a root store (`quotes-store.ts`), not in a routed component. Don't keep one-time flags in `history.state`: it comes back with the Back button.
- View Transitions: name only the element being opened (unique, like `quote-<id>`), skip them under `prefers-reduced-motion`, and keep the page working where they don't exist.

### UX and accessibility
- Every data view handles loading, error (with retry), empty and success.
- Semantic HTML, visible labels, visible focus, fully keyboard operable, WCAG AA contrast.
- Announce status changes (`role="status"`, `role="alert"`).
- Works from 360 px wide.
- Show friendly error text, never raw server errors.

### Frontend testing
- Vitest (CLI default). Test behavior: computed values, state transitions, error mapping.
- Use `HttpTestingController` for HTTP. Tests must not call the real API. Because they fake it, they can't catch a renamed route or field: check those against the real API.
- Test security helpers directly with hostile values (`//evil.example`, `https://…`), not only through a caller. Test guards and route order with the real `routes` in `app.spec.ts`.
- Tokens whose email matters come from `core/auth/fake-token.ts`; jsdom has no Web Locks, so stub `navigator.locks` to test the lock.
- For accessibility, assert the full list of `aria-*` attributes on the rendered input, so a duplicate or stray attribute fails the test.

### Frontend security
- Everything in the browser bundle is public: no secrets or keys, including in environment files.
- Don't log tokens. Keep access tokens in memory, not `localStorage`, unless I decide otherwise. Browser code never sees the refresh token.
- Login, refresh and logout go through `withAuthLock`: a refresh token sent twice revokes the session.
- Changing the auth contract means deploying the API, proxy and site together. A push to `main` deploys only the proxy and site, so deploy the API first when the site needs a new endpoint.
- Day 17: browser code can't hold a managed identity. The token has to be obtained server side, so propose the design and wait before building it.

## Git and PRs

- Never commit, push or open a PR unless I ask. I run git myself; stop at "files ready". When I do ask, don't add co-author trailers.
- Don't commit directly to `main`. Use one branch per piece, named like `day13-piece1-signals-zoneless`. Improvement work outside a lesson uses `feat/<name>` and no day scope in commit messages.
- Never commit `node_modules/`, `dist/` or `.angular/`.
- Week 3 work goes to the `thinkbridge-thinkschool` org so my mentor can open it.
- Commit messages follow Conventional Commits with the day as scope: `feat(day7): ...`, `fix:`, `docs:`, `test:`, `refactor:`, `chore:`.
- Keep commits small and focused. CI must be green before merge.
- Before suggesting a commit, show me `git status` and `git diff` highlights, and confirm no secret files are included.

## Documentation

- Update the README or `docs/` when behavior, setup steps or endpoints change.
- After each finished piece, add it to both learning logs: `LEARNING.md` and `quotes-api-LEARNING.md`. They are my private logs: they are kept outside the repo, on my machine only, never committed or pushed. Don't link to them from tracked files (README, docs).
- Keep docs accurate. Don't invent URLs, numbers or results. Mark unknowns as `TODO`.
- Write plainly and avoid filler.

## What not to do

- Don't guess at APIs or package versions. Check the docs or the installed version first.
- Don't follow a suggestion blindly just because it compiles. Verify it works in the container as well as locally.
- Don't expand scope beyond the task.
- Don't leave the repo in a broken state. If you can't finish, say what is left.
