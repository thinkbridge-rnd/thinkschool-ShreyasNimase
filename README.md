# ThinkSchool

My work for the ThinkBridge ThinkSchool program: backend foundations with .NET 10 (Week 1), an Angular frontend that uses the API (Week 3), then background work, messaging and caching (Days 18 to 21).

## What this is

The **Quotes API**: an ASP.NET Core 10 minimal API for quotes and collections of quotes, built up piece by piece.
**`frontend/quotes-web`** is the Angular 21 app that calls it: browse and search quotes, sign in to add and delete your own, and group quotes into collections.

- **Domain:** a rich `Quote` (validated factory, immutable text, soft delete) and a `Collection` aggregate that guards its own rules.
- **Outbox:** a quote delete and its event are saved in one transaction, and a relay publishes the event with retries, so a crash cannot leave a delete without its event ([details](docs/quotes-api.md#outbox)).
- **Background job:** the event then goes to a `BackgroundService`, which removes the quote from collections. The queue is in memory, so a crash loses waiting jobs ([details](docs/quotes-api.md#background-job)).
- **Messaging:** in Azure, the event goes to a Service Bus topic instead, with competing consumers, idempotent handlers and a dead-letter queue ([details](docs/quotes-api.md#service-bus)).
- **Cache:** the first pages of the public quote list are cached with `HybridCache`, in memory and optionally in Redis ([details](docs/quotes-api.md#cache)).
- **Auth:** its own HS256 JWTs with single-use rotating refresh tokens (kept in an `HttpOnly` cookie) and reuse detection, plus Microsoft Entra ID as a second token issuer.
  Claim-based and owner-only authorization policies, secure by default.
- **Data:** EF Core on SQLite locally and SQL Server (Azure SQL) in Azure.
- **Operations:** Serilog logs, OpenTelemetry traces, Application Insights, Polly resilience for the Entra metadata call, `GET /health`.
- **Delivery:** container image built from the csproj (no Dockerfile), deployed to Azure Container Apps with `azd`. The Angular app goes to Azure Static Web Apps, and a small proxy Function calls the API with a managed identity.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (the version is pinned in `global.json`)
- Docker Desktop: only for the SQL Server integration tests, the local trace dashboard and building the container image
- [Node.js](https://nodejs.org) `^20.19`, `^22.12` or `^24`: only for the Angular frontend in `frontend/quotes-web`
- Optional: `dotnet-ef` (`dotnet tool install --global dotnet-ef`) for migrations, Azure CLI and `azd` for deploying

## Run it locally

```powershell
cd src/QuotesApi
dotnet user-secrets init
# a random 256-bit signing key, a seed login. Secrets live in user-secrets, never in the repo.
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($b))
dotnet user-secrets set "SeedUser:Email" "admin@quotes.local"
dotnet user-secrets set "SeedUser:Password" "<choose one>"
dotnet run
```

The app creates `quotes.db` (SQLite, ignored by git) on first start and listens on `http://localhost:5011`.
Service Bus is optional locally: without `ServiceBus:Namespace` the app uses an in-memory queue ([setup](docs/quotes-api.md#service-bus)).
Try it with the ready-made requests in [`requests/`](requests) (VS Code "REST Client" or Visual Studio).
More detail (all endpoints, Entra tokens, tracing dashboard): [`docs/quotes-api.md`](docs/quotes-api.md).

## Run the frontend

With the API running on `http://localhost:5011` (above), in a second terminal:

```powershell
cd frontend/quotes-web
npm ci
npm start     # http://localhost:4200, /api is proxied to http://localhost:5011
```

Browsing, searching and opening a quote need no login. Adding or deleting a quote, **My quotes** and collections need you to sign in with the seed user above.
Details, behaviour and tests: [`frontend/quotes-web/README.md`](frontend/quotes-web/README.md).

## Run the tests

```powershell
dotnet test QuotesApi.slnx --filter "Category!=E2E"                        # everything CI runs (needs Docker running)
dotnet test tests/Quotes.Tests.Integration --filter "Db!=SqlServer"        # skip the SQL Server tests: no Docker needed
```

| Project | What | Needs |
| --- | --- | --- |
| `Quotes.Tests.Domain` | `Quote` and `Collection` rules | nothing |
| `Quotes.Tests.Unit` | validators, token services, resilience pipeline, the list cache, the background cleanup worker, the outbox relay, the Service Bus publisher and handlers, the proxy Function | nothing |
| `Quotes.Tests.Integration` | the real app over HTTP, on SQLite and on SQL Server 2022 | Docker for SQL Server |
| `Quotes.Tests.E2E` | read-only smoke tests against a deployed API | `QUOTES_E2E_BASE_URL`, otherwise skipped |

The honest breakdown (it is heavier on integration tests than a classic pyramid) is in [`docs/testing-strategy.md`](docs/testing-strategy.md).

The frontend has its own Vitest tests (from `frontend/quotes-web`: `npm test -- --watch=false`). They use `HttpTestingController` and never call the real API. `ci.yml` runs them and the build on every push; `deploy-web.yml` runs both again before each deploy.

## Folder map

| Path | What |
| --- | --- |
| [`src/QuotesApi`](src/QuotesApi) | The API |
| [`src/QuotesProxy`](src/QuotesProxy) | Azure Function between the Static Web App and the API; gets the managed-identity token |
| [`frontend/quotes-web`](frontend/quotes-web) | The Angular 21 app (quotes, My quotes, collections, login) |
| [`tests/`](tests) | Domain, unit, integration and E2E tests, plus `Shared/` test helpers |
| [`infra/`](infra) | Bicep for Azure (used by `azd`) |
| [`ops/`](ops) | Local operations files: the Aspire trace dashboard (`docker-compose.otel.yml`), Redis (`docker-compose.redis.yml`) and the k6 load tests (`loadtest/`) |
| [`requests/`](requests) | `.http` files for auth, quotes and collections |
| [`docs/`](docs) | Testing strategy, observability, configuration, ADRs, WHY, the long-form API guide |
| [`submissions/`](submissions) | Exercise and mentor-review material, by day and piece (screenshots, scripts, KQL, SQL practice on a separate `QuotesDb`, notes) |
| [`.github/`](.github) | GitHub Actions workflows |
| `azure.yaml`, `.azure/` | `azd` service and environment config (`.azure/` is local and ignored by git) |
| `QuotesApi.slnx`, `global.json`, `Directory.*.props`, `.editorconfig`, `coverlet.runsettings` | Solution and build settings |

## CI/CD

| Workflow | Runs |
| --- | --- |
| [`ci.yml`](.github/workflows/ci.yml) | On every push and on PRs to `main`: frontend tests and build in one job; in another, restore, build, test (everything except E2E) with TRX and coverage, upload both as artifacts. Fails on a red test, overall line coverage under 80%, or `QuotesApi.Auth` line coverage under 80% |
| [`day1-orders-ci.yml`](.github/workflows/day1-orders-ci.yml) | The Day 1 Orders exercise tests, only when that folder changes |
| [`deploy-web.yml`](.github/workflows/deploy-web.yml) | On pushes to `main` and `day17-piece1-static-web-apps`, never on PRs: frontend tests and build, .NET unit tests, then deploys the proxy Function and the site |

`deploy-web.yml` signs in to Azure with OIDC, so GitHub stores no Azure password. The API is not part of it: deploying the API is
manual with `azd` (below).

## Deploy

### API

The live API runs on Azure Container Apps. From the repo root, with `az login` and `azd` set up and the existing `quotes-api-dev` environment selected:

```powershell
azd package     # builds the container image without touching Azure
azd deploy      # pushes a new image to the existing app
```

`azd up` and `azd provision` create or change Azure resources; first-time setup (Key Vault secrets, the SQL database user) is in
[`docs/quotes-api.md`](docs/quotes-api.md#deploy-to-azure-azd--azure-sql).

### Frontend

```
Browser -> Static Web App /api -> linked Function (managed identity) -> Quotes API
```

Pushing to `main` deploys the site and the Function, not the API. When the site needs a new endpoint or the auth contract changes, deploy the API first. What the live API is missing today: [Live version](docs/quotes-api.md#live-version). Site: <https://icy-sky-00749f000.5.azurestaticapps.net>
(checks: [`verification.md`](submissions/day17/piece1-swa-deploy/verification.md)).
How it works, settings and limits: [`docs/quotes-api.md`](docs/quotes-api.md#frontend-on-azure-static-web-apps--proxy-function).

## More

- Decisions: [`docs/adr/`](docs/adr)
- Why a rich Quote: [`docs/WHY.md`](docs/WHY.md)
- Logs vs metrics vs traces: [`docs/observability.md`](docs/observability.md)
- Configuration and secrets: [`docs/configuration.md`](docs/configuration.md)
