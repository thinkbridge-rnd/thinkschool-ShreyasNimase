# Quotes API

A REST API for quotes and collections of quotes, started on Day 1 of the
ThinkBridge Academy program and extended since. It uses ASP.NET Core 10 minimal APIs and EF Core,
with SQLite locally and Azure SQL in Azure.

## Requirements

- .NET 10 SDK
- `dotnet-ef` tool (`dotnet tool install --global dotnet-ef`)
- Optional, for Entra tokens: Azure CLI (`winget install -e --id Microsoft.AzureCLI`)
- Optional, for the SQL Server tests and the container image: Docker Desktop

## Authentication setup (one time)

The API issues its own JWTs (HS256). The signing key and the seed user live in
user-secrets, never in the repo. From `src/QuotesApi/`:

```powershell
dotnet user-secrets init
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($b))   # 256-bit key
dotnet user-secrets set "SeedUser:Email" "admin@quotes.local"
dotnet user-secrets set "SeedUser:Password" "<choose one>"
```

`Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenLifetime` (`"00:15:00"`) and
`Jwt:RefreshTokenLifetime` (`"7.00:00:00"`, days before the dot) are in `appsettings.json`.
The app refuses to start if `Jwt:Key` is missing or shorter than 32 bytes, if a lifetime
is not positive, or if the access lifetime is not shorter than the refresh lifetime.
The seed user is created at startup when `SeedUser:Email` is set (user-secrets locally,
env vars in Azure), if it does not exist yet. The password is stored as a BCrypt hash.
Tests run as `Testing` without user-secrets, so they never seed.

**Where config comes from** (later wins): `appsettings.json` → `appsettings.{Environment}.json`
→ user-secrets (Development only) → environment variables. An env var uses `__` for `:`,
e.g. `$env:Jwt__AccessTokenLifetime = "00:05:00"`. In Azure, `Jwt:Key` and `SeedUser:Password`
come from Key Vault as Container Apps Key Vault references (see [Deploy to Azure](#deploy-to-azure-azd--azure-sql)).

**Live reload:** `Jwt:AccessTokenLifetime` and `Jwt:RefreshTokenLifetime` are re-read when
`appsettings.json` changes, with no restart. Issuer, audience and key are read once at startup
(the bearer validator uses them too), so changing them needs a restart.

The API also accepts **Microsoft Entra ID** tokens (see [Entra ID](#entra-id-second-issuer)).
`Entra:TenantId` and `Entra:ClientId` are in `appsettings.json`: they are public
identifiers, not secrets, and Entra needs no key here because its public signing
keys are downloaded at runtime. The app refuses to start if either is not a GUID.

## Run it

```
cd src/QuotesApi
dotnet run
```

The app applies EF Core migrations at startup, creating `quotes.db` on the
first run. The URL and port are printed in the console.

## Container image

The .NET SDK builds the image itself (`/t:PublishContainer`), so there is no Dockerfile. The settings are in `QuotesApi.csproj`:

```xml
<PropertyGroup Label="Container">
  <ContainerRepository>quotes-api</ContainerRepository>
  <ContainerImageTag>0.1.0</ContainerImageTag>
  <ContainerBaseImage>mcr.microsoft.com/dotnet/aspnet:10.0-alpine</ContainerBaseImage>
</PropertyGroup>
```

`ContainerImageName` is obsolete since .NET 8 (warning CONTAINER003), so this uses `ContainerRepository`. Port 8080 and the non-root `app` user (UID 1654) are SDK and base-image defaults.

```powershell
# from the repo root, Docker running
dotnet publish src/QuotesApi --os linux-musl --arch x64 /t:PublishContainer
$key = [Convert]::ToBase64String([byte[]](1..32 | ForEach-Object { Get-Random -Maximum 256 }))   # throwaway
docker run -d --name quotes-api -p 8080:8080 -e "Jwt__Key=$key" -e "ConnectionStrings__Quotes=Data Source=/tmp/quotes.db" quotes-api:0.1.0
curl.exe -i http://localhost:8080/health      # 200 Healthy
docker rm -f quotes-api
```

- **`--os linux-musl`, not `linux`:** Alpine uses musl. A `linux-x64` (glibc) build still produces an image with no warning, but it crashes on start with `DllNotFoundException: e_sqlite3`.
- **`Jwt__Key`:** the container runs as Production, so user-secrets are not loaded. Without the key, `ValidateOnStart` stops the app at boot.
- **`ConnectionStrings__Quotes`:** the default `quotes.db` would go in `/app`, which root owns, so the `app` user can't create it (`SQLite Error 14`). `/tmp` is writable, but its data is lost when the container is removed: use a volume or SQL Server for anything real.
- The image is 78.7 MB compressed (267 MB on disk).

`GET /health` runs an EF Core `DbContext` check (`AddDbContextCheck<QuoteDbContext>`), so `Healthy` means the database answers, not just that the process is up. It is `.AllowAnonymous()` because probes send no token, and the fallback policy would otherwise return 401.

## Deploy to Azure (azd + Azure SQL)

`azure.yaml` and `infra/` (Bicep) are at the repo root. The live app runs on Azure Container Apps
(`thinkschool-env`) and stores its data in Azure SQL (Basic, database `quotes`) in `rg-quotes-api-dev`.
Data survives restarts and redeploys, unlike the old `/tmp` SQLite.

- **Passwordless:** the server allows Entra logins only. The app connects as its user-assigned managed
  identity (`Authentication=Active Directory Managed Identity;User Id=<client id>`), and the person who
  runs `azd` becomes the Entra admin. No SQL password exists anywhere.
- **Config from Bicep:** `Database__Provider=SqlServer`, `ConnectionStrings__Quotes`, `SeedUser__Email`, `ServiceBus__Namespace`.
- **Secrets from Key Vault:** `Jwt__Key` and `SeedUser__Password` are Container Apps secrets that are
  **Key Vault references** (`keyVaultUrl` + `identity`) to `jwt-key` and `seed-user-password` in the
  environment's vault (RBAC). The app identity has *Key Vault Secrets User*; the person running `azd`
  has *Key Vault Secrets Officer*. No secret value passes through Bicep, azd or Git.
- **Retries:** `EnableRetryOnFailure()` on the SQL Server provider absorbs Azure SQL's transient errors.

First deploy, from the repo root:

```powershell
azd env set SEED_USER_EMAIL "admin@quotes.test"
azd provision      # vault, SQL, firewall, env vars (see note below)

# put the two secrets in the vault once, never printed (-o none)
$kv = azd env get-value AZURE_KEY_VAULT_NAME
az keyvault secret set --vault-name $kv --name jwt-key            --value '<base64, 32+ bytes>' -o none
az keyvault secret set --vault-name $kv --name seed-user-password --value '<choose one>'        -o none
```

On a brand-new environment the first `azd provision` creates the vault before the secrets exist, so the
Container App can't start yet: set the two secrets, then run `azd provision` again.

Then, once, in the portal: SQL database `quotes` → Query editor → sign in with Entra (allow your IP if asked):

```sql
CREATE USER [<AZURE_SQL_IDENTITY_NAME>] FROM EXTERNAL PROVIDER;   -- azd env get-values
ALTER ROLE db_owner ADD MEMBER [<AZURE_SQL_IDENTITY_NAME>];      -- migrations run at startup
```

```powershell
azd deploy         # new image; startup migrates, then seeds the user
```

A database user for an identity can't come from Bicep: an Entra admin creates it with T-SQL.
Remove your IP firewall rule afterwards and keep `AllowAzureServices`. Data is only visible through a
query (Query editor), not on any portal overview page, and `DELETE /api/quotes/{id}` only sets
`IsDeleted`, so deleted rows stay in the table.

Dev shortcuts: migrations at startup (so the app is `db_owner`), a seed user created at startup (email from Bicep, password from Key Vault), the
"Allow Azure services" rule instead of a private endpoint, a person instead of an Entra group as admin.

### Live version

Last deployed on 2027-01-01, with the [outbox](#outbox), the [list cache](#cache) (memory only), My quotes and all collection
endpoints. A push to `main` deploys only the site and the proxy, so run `azd deploy` before merging a change that needs a new
endpoint.

If the upload to the registry fails with `CONTAINER1001` and `RequestedRangeNotSatisfiable`, run it again with
`$env:SDK_CONTAINER_REGISTRY_PARALLEL_UPLOAD = "false"`.

**Roll back:** every deploy keeps its image in the registry, so point the app at the previous tag:

```powershell
$acr = az acr list -g rg-quotes-api-dev --query "[0].loginServer" -o tsv
az containerapp update -n quotes-api -g rg-quotes-api-dev --image "$acr/thinkschool-shreyasnimase/quotes-api-quotes-api-dev:<previous tag>"
```

The database is not rolled back, so this is safe only while the newer migrations just add things. If the new site is already
live, roll the site back first.

## Frontend on Azure (Static Web Apps + proxy Function)

```
Browser -> Static Web App /api -> linked Function (managed identity) -> Quotes API
```

A browser can't hold a managed identity and the functions built into Static Web Apps don't support one, so a separate
Function app (`src/QuotesProxy`, .NET 10, Flex Consumption) makes the call. Linking it needs the Standard plan.

| Call | Token sent to the API |
| ---- | --------------------- |
| `GET /api/quotes`, `GET /api/quotes/{id}` | The Function's managed identity |
| `GET /api/quotes/mine`, `POST /api/quotes`, `DELETE /api/quotes/{id}` | The signed-in user's, from the `X-User-Token` header |
| All six `/api/collections` calls, reads included, because a collection belongs to a user | The signed-in user's, from the `X-User-Token` header |
| `POST /api/auth/login`, `refresh`, `logout` | None |

- **Only these fourteen calls are forwarded.** The proxy passes back the status, the body, `X-Total-Count` and `Set-Cookie`. On the three auth calls it also forwards the `quotes_refresh` cookie (no other cookie) and the `X-Quotes-Auth` header. Its HTTP client stores no cookies, so one user's cookie is never sent for another.
- **The incoming `Authorization` header is never forwarded:** Static Web Apps replaces it with its own token.
- **Errors:** 502 when the identity token can't be obtained or the API can't be reached, 504 on a timeout (30 s). A read never falls back to an anonymous call, because that would hide a broken identity.
- **Direct calls to the Function are refused** (401): linking it turns on sign-in that accepts only the Static Web App.
- **No stored secrets:** the Function uses its identity for the API, its storage and Application Insights. Settings are listed in [`configuration.md`](configuration.md#proxy-function-settings).

Azure resources, all in `rg-quotes-web-dev`, created with the Azure CLI and not in `infra/`: `swa-quotes-web`,
`func-quotes-proxy-sn01`, `stquotesproxysn01` and `id-github-deploy-web` (the identity GitHub Actions signs in with).

`.github/workflows/deploy-web.yml` deploys the Function and the site after the tests pass. It reads the site's deployment
token at run time and stores nothing. It needs three repository variables: `AZURE_CLIENT_ID` (of `id-github-deploy-web`),
`AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`.

Limits: the API's reads are public, so they can still be called without the proxy; there is no custom domain.

First deployed on 2026-12-25. Live checks: [`verification.md`](../submissions/day17/piece1-swa-deploy/verification.md).

## Endpoints

| Method | Path                        | Auth      | Description                                              | Success                 | Errors   |
| ------ | --------------------------- | --------- | -------------------------------------------------------- | ----------------------- | -------- |
| POST   | `/api/auth/login`           | -         | Log in. Body: `{"email": "...", "password": "..."}`      | 200 + access token and cookie | 400, 401 |
| POST   | `/api/auth/refresh`         | -         | New tokens. Refresh cookie + `X-Quotes-Auth` header      | 200, or 204 with no cookie | 400, 401 |
| POST   | `/api/auth/logout`          | -         | Revoke the refresh token. Refresh cookie + `X-Quotes-Auth` header | 204 | 400      |
| GET    | `/api/quotes?search=S&page=N&size=N` | -  | List or search quotes, newest first (defaults: page 1, size 10, max 100) | 200 + `X-Total-Count` | 400 |
| GET    | `/api/quotes/mine?search=S&page=N&size=N` | Bearer | List or search the quotes you created. Same paging and order as the list, never cached | 200 + `X-Total-Count` | 400, 401, 403 |
| POST   | `/api/quotes`               | Bearer + `can-write-quotes`     | Create a quote. Body: `{"author": "...", "text": "..."}`. The caller becomes its owner | 201 + `Location` header | 400, 401, 403 |
| GET    | `/api/quotes/{id}`          | -         | Get one quote. Also returns `ownerId`, so the web app can tell whether the user may delete it | 200                     | 404      |
| DELETE | `/api/quotes/{id}`          | Bearer + `can-delete-own-quote` | Delete a quote you created (soft delete). The event is saved in the [outbox](#outbox); a [background job](#background-job), or [Service Bus](#service-bus) when configured, then removes the quote from collections | 204                     | 401, 403, 404 |
| POST   | `/api/collections`          | Bearer + `can-write-quotes`     | Create a collection. Body: `{"name": "..."}`. The caller becomes its owner | 201 + `Location` header | 400, 401, 403 |
| GET    | `/api/collections`          | Bearer + `can-list-own-collections` | List your collections, oldest first, each with `id`, `name` and `quoteIds`. Not paged. A deleted quote's id stays until the background job removes it | 200 | 401, 403 |
| GET    | `/api/collections/{id}`     | Bearer + `can-read-own-collection` | Get your collection with its quotes, in the order they were added (soft-deleted quotes are left out) | 200 | 401, 403, 404 |
| DELETE | `/api/collections/{id}`     | Bearer + `can-edit-own-collection` | Delete your collection (the row is removed, not marked). Its quotes are kept | 204 | 401, 403, 404, 409 |
| POST   | `/api/collections/{id}/items` | Bearer + `can-edit-own-collection` | Add a quote to your collection. Body: `{"quoteId": N}` | 200                     | 400, 401, 403, 404, 409 |
| DELETE | `/api/collections/{id}/items/{quoteId}` | Bearer + `can-edit-own-collection` | Remove a quote from your collection        | 204                     | 400, 401, 403, 404, 409 |
| GET    | `/health`                   | -         | Health check, including the database (`text/plain`)     | 200 `Healthy`           | 503 `Unhealthy` |

Validation rules: `author` and `text` are required; author max 200 characters,
text max 1000 (leading and trailing spaces are trimmed first). `page` must be 1 or more, and `size` must be between 1 and 100.
Errors use the standard `ProblemDetails` / `ValidationProblemDetails` format. Bad input returns a 400
`ValidationProblemDetails` with an `errors` entry named after the field: `author`, `text`, `search`, `page`, `size`,
or `name` (a collection name must be 3 to 80 characters). Other broken business rules, such as adding a quote
that is already in the collection, return a plain 400 `ProblemDetails`. A 409 means someone else changed the collection at
the same moment; try again.

Search: `search` is optional and matches any part of `author` or `text`; `%`, `_` and `[` are ordinary
characters. It is trimmed, a blank value means no filter, and more than 100 characters is a 400. SQLite
ignores case for ASCII letters only; SQL Server follows the column collation. The `X-Total-Count` response
header is the number of matching quotes across all pages, without soft-deleted ones.

### Authentication

`POST /api/auth/login` returns the access token in the body:

```json
{ "access_token": "eyJ...", "expires_in": 900 }
```

The refresh token is set in the `quotes_refresh` cookie, never in the body, so page scripts can't read it. The cookie is
`HttpOnly`, `Secure`, `SameSite=Strict`, limited to `Path=/api/auth` and lasts as long as the token. Refresh and logout
also need an `X-Quotes-Auth` header (any value) as extra CSRF protection.

Send the access token on every call marked Bearer above: `Authorization: Bearer <access_token>`.
An Entra access token works in the same header.
Wrong email and wrong password both return the same `401`. When the access token
expires, trade the refresh cookie for new tokens at `POST /api/auth/refresh`.

| Request                       | Response                                                                    |
| ----------------------------- | --------------------------------------------------------------------------- |
| POST/DELETE without a token   | `401`, `WWW-Authenticate: Bearer`                                            |
| POST/DELETE with a valid token | `201` / `204`                                                               |
| POST/DELETE with an expired token | `401`, `WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at '...'"` |
| POST with a valid token but no `quotes.write` scope | `403` (see [Authorization](#authorization-policies)) |
| DELETE of someone else's quote | `403`                                                                       |

### Refresh tokens: rotation and reuse detection

| Token   | Lifetime | Where it lives                                         | Revocable? |
| ------- | -------- | ------------------------------------------------------ | ---------- |
| Access  | 15 min   | JWT, checked by signature only (stateless)             | No         |
| Refresh | 7 days   | Opaque random string; the server stores its SHA-256 hash in `RefreshTokens` | Yes |

`RefreshTokens` table: `TokenHash` (unique), `UserId`, `FamilyId`, `CreatedAt`,
`ExpiresAt`, `RevokedAt`, `ReplacedByTokenHash`. The raw token is never stored, so
a database leak gives no usable tokens. SHA-256 (not BCrypt) is used because the
token is 64 random bytes, so it can't be guessed, and a deterministic hash can be
looked up by value.

**Rotation:** every refresh token is single-use. Each login starts a new family;
each refresh burns the old token and issues a new one in the same family:

```
login        -> R1                 (new FamilyId)
refresh(R1)  -> R2                 R1: RevokedAt = now, ReplacedByTokenHash = hash(R2)
refresh(R2)  -> R3                 R2: RevokedAt = now, ReplacedByTokenHash = hash(R3)
logout(R3)   -> 204                R3: RevokedAt = now
```

**Reuse detection:** a token that was already replaced should never come back. If
it does, two parties hold it (the user and a thief), so every token in the family
is revoked and everyone in that family must log in again. Other logins (other
families) are not affected.

```
login            -> R1
refresh(R1)      -> R2       real user
refresh(R1)      -> 401      replay of the stolen R1: reuse, whole family revoked
refresh(R2)      -> 401      the chain is dead; log in again
```

Reuse is logged as a security event (from `Refresh_ReusedToken_RevokesWholeChain`):

```
warn: QuotesApi.Auth.RefreshTokenService[0]
      SECURITY: refresh token reuse detected for user 2, family 9de7b63f-b65f-43c8-8a4b-d971ee2e01d9. Whole family revoked.
```

| Refresh request                              | Response |
| -------------------------------------------- | -------- |
| Valid, active token                          | `200` + new `access_token` and cookie |
| Unknown, expired or logged-out token         | `401`, cookie cleared |
| Already-rotated token (reuse)                | `401`, whole family revoked, `SECURITY` warning logged |
| No cookie                                    | `204`    |
| No `X-Quotes-Auth` header                    | `400`    |

Invalid and reuse both return a plain `401`, so the caller can't tell why it
failed. Logout returns `204` even for an unknown token, so it can be repeated
safely and doesn't reveal which tokens exist.

**Known limits (what would break this):**

- A page reload in the middle of a refresh can lose the new cookie, and the next refresh then looks like reuse. The web
  app holds a Web Lock so that its own tabs never send one token twice.
- Two refreshes sent at the same moment with the same token: a concurrency check
  lets only one win, and the other is treated as reuse, which logs the user out. A
  short grace period would fix it.
- Access tokens stay valid for up to 15 minutes after logout or family
  revocation, because they are stateless JWTs.
- The `RefreshTokens` table grows forever; expired rows need a cleanup job.

### Entra ID (second issuer)

Internal callers use the API's own JWT. SPA users sign in with Microsoft Entra ID,
so passwords, MFA and lockout are Entra's job. Both schemes run side by side:

| Scheme     | Issuer (`iss`)                                          | Signed with                         | Validated against |
| ---------- | ------------------------------------------------------- | ----------------------------------- | ----------------- |
| `LocalJwt` | `QuotesApi`                                             | HS256, `Jwt:Key` from user-secrets  | the same key      |
| `Entra`    | `https://login.microsoftonline.com/{tenant}/v2.0`       | RS256, Microsoft's private key      | Entra's public keys (JWKS), fetched from the Authority |

A **policy scheme** (`LocalOrEntra`, the default) reads the token's `iss` and
forwards the request:

```
Authorization: Bearer <token>
        │
        ▼
 LocalOrEntra ── iss == https://login.microsoftonline.com/{tenant}/v2.0 ──► Entra
        │
        └────── anything else (own token, no token, junk) ───────────────► LocalJwt
```

Reading `iss` before validation is safe: it only picks the validator, which then
checks the signature, issuer, audience and lifetime. A forged `iss` lands on a
handler whose keys didn't sign it and gets `401`. A token that can't be decoded
also goes to `LocalJwt` and gets `401`, not `500`.

Entra validation: `Authority = https://login.microsoftonline.com/{tenant}/v2.0`,
`ValidAudiences = [{clientId}, api://{clientId}]`, lifetime checked with a
1-minute clock skew.

**App registration (Azure portal → Microsoft Entra ID → App registrations):**

1. New registration `QuotesApi`, single tenant, no redirect URI.
2. Expose an API: Application ID URI `api://{clientId}`, scopes `access_as_user` and `quotes.write`.
   POST needs `quotes.write` in the token's `scp` (see [Authorization](#authorization-policies)); a token with only `access_as_user` gets `403`.
3. Add a client application: `04b07795-8ddb-461a-bbee-02f9e1bf7b46` (Azure CLI) with both scopes, so it can get tokens without a consent prompt.
4. Manifest: `"requestedAccessTokenVersion": 2`, so tokens use the v2 issuer above.

**Call it with an Entra token** (Git Bash):

```bash
az login --tenant <tenant-id> --allow-no-subscriptions
T=$(az account get-access-token --resource api://<client-id> --query accessToken -o tsv)
curl -i -X POST http://localhost:5011/api/quotes \
  -H "Authorization: Bearer $T" -H "Content-Type: application/json" \
  -d '{"author":"Entra","text":"Delegated identity works."}'
# HTTP/1.1 201 Created
```

| Request                                                   | Response |
| --------------------------------------------------------- | -------- |
| Entra token for this API with `scp` containing `quotes.write` | `201`    |
| Entra token for this API without `quotes.write` in `scp`  | `403`    |
| Own JWT from `/api/auth/login`                            | `201`    |
| Token claiming the Entra issuer but signed with another key | `401`  |
| Entra token for another API (wrong `aud`)                 | `401`    |
| `Bearer aaa.bbb.ccc`                                      | `401`    |

Covered offline by `EntraAuthTests`: the tests swap Entra's key download for a
fake RSA key, so they need no network or real token.

**Known limits (what would break this):**

- An app registration still on v1 tokens (`iss = https://sts.windows.net/{tenant}/`) gets `401` on every Entra call.
- The first Entra request needs outbound HTTPS to `login.microsoftonline.com` to fetch the keys. Brief failures are retried (see [Resilience](#resilience)).
- Only this tenant is accepted (exact issuer match). Multi-tenant would need issuer checks per `tid`.
- An Entra user gets a `Users` row on their first authenticated request, matched on the `oid` claim. It has no email or password.

### Authorization (policies)

Authentication answers "who are you?" and fails with `401`. Authorization answers
"may you do this?" and fails with `403`. Endpoints name a **policy**, never a role,
so each rule lives in one place (`Extensions/AuthExtensions.cs`) and endpoints
don't change when a rule does.

| Policy                  | Kind         | Rule                                                        | Used by              |
| ----------------------- | ------------ | ----------------------------------------------------------- | -------------------- |
| `can-write-quotes`      | Claim-based  | `scope` (local) or `scp` (Entra) contains `quotes.write`    | `POST /api/quotes`, `POST /api/collections` |
| `can-delete-own-quote`  | Custom requirement | The quote's `OwnerId` equals the caller's user id (`Users.Id`) | `DELETE /api/quotes/{id}` |
| `can-edit-own-collection` | Claim + custom requirement | `quotes.write` **and** the collection's `OwnerId` equals the caller's id | `DELETE /api/collections/{id}`, `POST /api/collections/{id}/items`, `DELETE /api/collections/{id}/items/{quoteId}` |
| `can-read-own-collection` | Custom requirement | The collection's `OwnerId` equals the caller's id. No write scope, so a read-only token can read | `GET /api/collections/{id}` |
| `can-list-own-collections` | Claim-based | The caller has a user id. The query filters by that id, so no owner check is needed | `GET /api/collections` |

**Secure by default.** `AddAuthorizationBuilder().SetFallbackPolicy(...)` sets a fallback policy of
`RequireAuthenticatedUser()`. It applies to every endpoint that names no policy, so
a forgotten endpoint answers `401` instead of being open. Public endpoints opt out
with `.AllowAnonymous()`: only `/api/auth/*`, the two quote GETs and `/health` do.
`EndpointPolicyGuardTests` reads every mapped endpoint and fails, naming the route,
if a POST/PUT/PATCH/DELETE names no policy and isn't marked `.AllowAnonymous()`.

**Scopes.** Local tokens carry `"scope": ["quotes.read", "quotes.write"]` (every
local user gets both). Entra sends `scp` as one space-separated string, so the
policy splits it on spaces before looking for `quotes.write`. A plain
`RequireClaim("scope", "quotes.write")` compares the whole value and would reject
`"quotes.read quotes.write"`.

**Ownership.** `POST` stores the caller's id from the signed token as the quote's
`OwnerId` (never from the request body). `QuoteOwnerRequirement` names the rule.
`QuoteOwnerHandler` decides it: it is resolved from DI (scoped, it uses
`IQuoteRepository`), reads `{id}` from the route, loads the quote and calls
`Succeed` only for the owner. A missing quote is let through so the endpoint
returns `404`, not a `403` that would hint the quote exists.
Collections work the same way: `POST /api/collections` takes the owner from the
token (the body only has `name`), and `CollectionOwnerHandler` checks ownership on
every `/api/collections/{id}` endpoint. The two lists, `GET /api/quotes/mine` and
`GET /api/collections`, have no id to check: their query filters by the caller's id.

```
DELETE /api/quotes/5 + Bearer token
  no / bad token                      -> 401  (authentication)
  quote 5 doesn't exist               -> 404  (handler lets it through)
  quote 5 owned by the caller         -> 204
  quote 5 owned by someone else       -> 403  (handler never calls Succeed)
```

Covered by `AuthorizationTests` (read-only scope, no scope, own quote, someone
else's quote, missing quote), `EntraAuthTests` (`scp` without write gives `403`;
`"quotes.read quotes.write"` gives `201`), `CollectionAuthorizationTests` (401/403/2xx
for collections, owner taken from the token, missing collection gives `404`) and
`EndpointPolicyGuardTests`. CI (`.github/workflows/ci.yml`) runs all four test
projects on every push and on pull requests to `main`, with no secrets
(see [CI](#ci)).

**Known limits (what would break this):**

- The `UseGuidUserIds` migration deletes all users, quotes, collections and refresh tokens, and cannot be reversed.
- Every local user gets `quotes.write`. Taking it away only takes effect when their current access token expires.
- The same person signing in locally and through Entra is two users. They are never linked by email, which would allow account takeover.
- A deactivated user (`IsActive = false`) cannot log in or refresh, and an Entra user is refused. A local access token already issued works until it expires. There is no endpoint to deactivate a user yet.
- The handler and `DeleteAsync` each load the quote: two queries, and a small check-then-act gap (harmless today, since an owner never changes).
- An access token keeps working after its refresh chain is revoked, until it expires (up to 15 minutes): it is a signed JWT checked without the database. `RefreshTokenTests.AccessToken_StillWorks_AfterItsChainIsRevoked_UntilExpiry` documents this.

### Example

```powershell
# Ready-made requests live in requests/*.http (VS Code REST Client or Visual Studio). Or by hand:
# login.json = {"email":"...","password":"..."}  (git-ignored, keep it out of the repo)
$token = (Invoke-RestMethod -Method Post -Uri http://localhost:5011/api/auth/login -ContentType "application/json" -InFile login.json).access_token
curl.exe -i -X POST http://localhost:5011/api/quotes -H "Authorization: Bearer $token" -H "Content-Type: application/json" -d '{"author":"Grace Hopper","text":"The most dangerous phrase in the language is: we''ve always done it this way."}'
```

## Cache

`GET /api/quotes` is cached with `HybridCache` when `search` is empty and `page` is 10 or less. Searches and later pages
always read the database, so anonymous input can't fill the cache. `GET /api/quotes/mine` is never cached, because the
cached list is shared by every caller.

```
memory (10 s, per instance) -> Redis (30 s, shared) -> database
```

- The key is `quotes:list:{page}:{size}`. Every entry has the tag `quotes`, which a create or delete invalidates.
- Concurrent misses for one key on one instance run one database load.
- Redis is used only when `ConnectionStrings:Redis` is set. Otherwise the cache is memory only. The deployed app has no
  Redis.
- The `QuotesApi` meter counts `quotes.list.requests` and `quotes.list.loads`. They are not sent to the local trace
  dashboard; read them with `dotnet-counters`.

To run with Redis, from the repo root:

```
docker compose -f ops/docker-compose.redis.yml up -d
$env:ConnectionStrings__Redis = "127.0.0.1:6379"
dotnet run --project src/QuotesApi
```

**Limits:** another instance can show old data until its copy expires, and a change made directly in the database shows
only after expiry. With Redis stopped, requests still succeed, but one that has to reload can wait for the 5 second Redis
timeout.

**Measured locally** (about 10,000 quotes, 50 users for 60 s, median of three runs): p99 went from 226 ms to 32 ms,
requests/sec from 951 to 5946 and database queries/sec from about 1900 to about 0.9, with a 99.99% hit rate. 100
simultaneous requests on an empty cache ran 1 database load instead of 100. The scripts are in `ops/loadtest/`.

## Outbox

A delete has to do two things: mark the quote deleted and tell the rest of the system. If the app published directly after
the save, a crash in between would lose the event. Instead, the delete and an `OutboxMessages` row are saved in one
`SaveChangesAsync`, so both are committed or neither is.

```
DELETE /api/quotes/{id} -> one save: IsDeleted = true + OutboxMessages row -> 204
OutboxRelay (every 5 s) -> read unsent rows -> publish -> set SentAtUtc
```

`OutboxRelay` is the only publisher. Each pass takes up to 20 unsent rows, oldest first, and saves after each one. A failed
publish adds to `Attempts`, stores the exception type in `LastError` and is tried again on the next pass.

**Delivery is at least once:** a crash after the publish but before `SentAtUtc` is saved sends the same message again. The
repeat has no extra effect, because the consumers are idempotent.

| Crash point | After a restart |
| --- | --- |
| Before the save | Nothing happened: the quote is not deleted and there is no row |
| After the save, before the publish | The row is unsent, so the relay publishes it |
| After the publish, before `SentAtUtc` is saved | The row is unsent, so it is published again with the same `MessageId` |

**Limits:** collections are cleaned up to about 5 seconds after the delete. Sent rows are never purged. Failing rows are
retried forever, and 20 of them would hold up newer ones. Two app instances can send the same row twice. With the
in-memory queue, a row counts as sent once the job is queued, so a crash before the job runs still loses it.

## Background job

This is the default. When `ServiceBus:Namespace` is set, [Service Bus](#service-bus) replaces it.

A deleted quote is only marked `IsDeleted`, so collections would keep its entry and it would still count toward the
50-item limit. The [outbox](#outbox) relay puts the id on an in-memory queue (a bounded `Channel<int>`, 100).
`QuoteCleanupService`, a `BackgroundService`, then removes the entry from each collection.

**Shutdown:** `StopAsync` closes the queue and starts a 20 second timer. Queued jobs still finish, because they use the
worker's own token rather than `stoppingToken`. At the limit the current job is cancelled and the number still waiting
is logged.

**Limits:** a crash loses waiting jobs, and each app instance has its own queue. When the queue is full, the outbox row
stays unsent and the relay tries again. A failed job is logged and not retried, except after a concurrency conflict (3 attempts in total).

| Option | Use it for | Survives a restart |
| --- | --- | --- |
| `IHostedService` | Short start and stop tasks, or your own loop or timer | No |
| `BackgroundService` | A long-running loop such as draining a queue (implements `IHostedService`) | No |
| Hangfire (not used here) | Stored jobs with retries, cron schedules and a dashboard | Yes, with persistent storage |

Use Hangfire over a hosted service when a job must survive restarts, or needs retries, scheduling or a dashboard.

## Service Bus

Optional. With `ServiceBus:Namespace` set, the [outbox](#outbox) relay publishes `QuoteDeleted` to the topic
`quote-events` instead of using the in-memory queue. The deployed app sets it (since 2026-12-29); by default a local run
does not.

```
OutboxRelay -> topic quote-events
               |-- cleanup: two competing workers remove the quote from collections
               `-- audit:   one worker writes a log line
```

**Setup:** a Standard namespace (Basic has no topics) with the topic `quote-events` and the subscriptions `cleanup` and
`audit`, each with a max delivery count of 3. There is no connection string: the API signs in with
`DefaultAzureCredential` and needs the roles Azure Service Bus Data Sender and Data Receiver. Being Owner is not enough.

The namespace is in its own resource group, `rg-quotes-servicebus-dev`. It and the app identity's two roles were created by
hand, not by Bicep. Without the roles a delete still returns 204, but its outbox row stays unsent and collections are not
cleaned until the roles are fixed.

To use Service Bus in a local run, use a separate namespace from the deployed app:

```powershell
dotnet user-secrets set "ServiceBus:Namespace" "<namespace>.servicebus.windows.net" --project src/QuotesApi
```

**Publishing:** only the outbox relay publishes, with a 10 second limit per message. A failure never reaches the caller:
the relay logs it and tries again. A timeout does not prove the message was not sent: the broker may have accepted it.

**Idempotency:** Service Bus can deliver a message more than once. `MessageId` is always `quote-deleted-{id}`, and the
`ProcessedMessages` table (key: `Subscription` + `MessageId`) records what is done. `cleanup` saves that row and the
removals in one `SaveChangesAsync`, so both are committed or neither is. `audit` cannot save its log line with the row, so
a crash between them can repeat the line.

| Case | Action | In the dead-letter queue |
| --- | --- | --- |
| Success, or a repeat | Complete | No |
| Handler throws | Abandon, so it is delivered again | After the 3rd failure: `MaxDeliveryCountExceeded`, delivery count 3 |
| Body cannot be read | Dead-letter at once | `UnreadableBody`, delivery count 0 |
| No `MessageId` | Dead-letter at once | `MissingMessageId`, delivery count 0 |

To read it in the portal: topic > subscription > Service Bus Explorer > Dead-letter > Peek from start.

**Shutdown:** the processors stop and wait for running messages, which have a 20 second limit.

**Limits:** nothing purges `ProcessedMessages` or the dead-letter queues. Every API using the same namespace competes for the same messages, so don't
point a local API at the deployed app's namespace. To switch Service Bus off, remove `ServiceBus__Namespace` from
`infra/resources.bicep` and run `azd provision`; the app then uses the in-memory queue.

## Logging

Serilog replaces the default logger (`builder.Services.AddSerilog(...)` in `Program.cs`, with no static `Log.Logger`, so the many test hosts don't clash).

- **Structured:** templates such as `"Created quote {QuoteId} by {Author}"`, never `$"..."`, so `QuoteId` is a field you can query.
- **Correlated:** `UseCorrelationId()` (`Extensions/LoggingExtensions.cs`) runs first in the pipeline. It pushes `CorrelationId` (the request's `TraceIdentifier`) into the log context and returns it as the `X-Correlation-ID` response header. Every line of a request carries it, including the `UseSerilogRequestLogging` summary line and errors from the exception handler.
- **Calling app:** for a request with a valid Entra token, the summary line (`UseRequestLogging()`) also carries `CallerAppId`, the application (client) ID in the token's `azp` claim.
- **Levels in config** (`"Serilog"` section):

| Category | appsettings.json | Development |
| -------- | ---------------- | ----------- |
| Default (our code) | Information | Information |
| `Microsoft.AspNetCore` | Warning | Warning |
| `Microsoft.EntityFrameworkCore` | Warning | Warning |
| `Microsoft.EntityFrameworkCore.Database.Command` | (Warning, inherited) | Information: one "Executed DbCommand" line with the SQL per query |

One request in Development (`CorrelationId`, then the W3C `TraceId` and `SpanId`; see [Tracing](#tracing)):

```
13:33:47 [INF] 0HNQMIG8K2SUQ:00000002 0629da9d7c35422f7c671489dfc25477 b46217aff6b2838f QuotesApi.Repositories.QuoteRepository Fetching quotes page 1 with size 10 {...}
13:33:47 [INF] 0HNQMIG8K2SUQ:00000002 0629da9d7c35422f7c671489dfc25477 ccb163f820a54d23 Microsoft.EntityFrameworkCore.Database.Command Executed DbCommand (0ms) [...] LIMIT @p1 OFFSET @p {...}
13:33:47 [INF] 0HNQMIG8K2SUQ:00000002 0629da9d7c35422f7c671489dfc25477 b46217aff6b2838f Serilog.AspNetCore.RequestLoggingMiddleware HTTP GET /api/quotes responded 200 in 1.8484 ms {...}
```

The EF line has its own `SpanId`: it is logged while the EF span is the current `Activity`.

## Tracing

OpenTelemetry (`Extensions/TelemetryExtensions.cs`, `builder.Services.AddTelemetry(...)`) turns every request into a trace:

- ASP.NET Core instrumentation: one server span per request, and an incoming `traceparent` header continues the caller's trace
- EF Core instrumentation (a beta package, pinned exactly): one child span per SQL command
- HttpClient instrumentation: outbound calls, e.g. the Entra metadata/JWKS download
- a custom span `refresh-token.rotate` in `RefreshTokenService.RotateAsync`, tagged `user.id`, `token.family_id` and `rotate.outcome`. Reuse detection adds a `token.reuse_detected` event and marks the span as an error. The raw token and the email are never tags.

Spans go to an OTLP exporter only when `OpenTelemetry:OtlpEndpoint` is set. `appsettings.Development.json` sets `http://localhost:4317`, and the base config and tests leave it unset, so they never try to reach a collector. Serilog's `{TraceId}` reads the same `Activity.Current`, so a log line's trace id is the id you look for in the dashboard.

Run the standalone Aspire dashboard locally (Docker), then the API, then open the UI:

```
docker compose -f ops/docker-compose.otel.yml up -d    # aspire-dashboard:13.6.5: UI 18888, OTLP host 4317 -> 18889 (gRPC), 4318 -> 18890 (HTTP)
dotnet run --project src/QuotesApi                  # Development
# open http://localhost:18888, Traces, resource quotes-api
docker compose -f ops/docker-compose.otel.yml down     # when done
```

The compose file maps host port 4317 to the dashboard's OTLP port 18889, so the app's endpoint stays the standard `localhost:4317`. `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true` skips the login token: fine on a dev machine, never on a shared one. The dashboard keeps telemetry in memory only, so restarting it clears every trace.

`GET /api/quotes` shows the server span with an EF span under it. `POST /api/auth/refresh` shows `refresh-token.rotate` with its EF spans (lookup, find user, update + insert) under it.

## App Insights

The same OpenTelemetry pipeline also exports traces, metrics and logs to Azure Application Insights (`Azure.Monitor.OpenTelemetry.AspNetCore`, `UseAzureMonitor()` in `TelemetryExtensions`), but only when `ApplicationInsights:ConnectionString` is set. That value comes from Key Vault and is never written in appsettings or code.

- **Key Vault:** `Program.cs` adds Key Vault as a config source when `KeyVault:Uri` is set, using `DefaultAzureCredential`. Locally that is your `az login`; in Azure it would be the managed identity. The secret `ApplicationInsights--ConnectionString` becomes the config key `ApplicationInsights:ConnectionString`, because `--` stands for `:`.
- **Logs:** `AddSerilog(..., writeToProviders: true)` also passes Serilog events to the OTel logger, so they land in `traces` with their properties in `customDimensions`.
- **Exporter loop:** HttpClient tracing skips `*.applicationinsights.azure.com` (`IsAzureMonitorIngestion`). Otherwise the exporter's own uploads (`POST /v2.1/track`) would be traced and exported, over and over.
- **Tests and CI never reach Azure:** neither key is in appsettings, and `TestAuth` blanks both, because that host runs as Development and would otherwise read user-secrets.

Local setup (one time, after `az login`). You need the *Key Vault Secrets Officer* (or *Secrets User*) role on the vault:

```
dotnet user-secrets set "KeyVault:Uri" "https://kv-quotes-sn01.vault.azure.net/" --project src/QuotesApi
dotnet run --project src/QuotesApi  # data shows in App Insights > Logs after 2-5 min (a new resource can take longer)
```

Resources (resource group `rg-quotes-dev`, centralindia): `log-quotes-sn01` (Log Analytics), `appi-quotes-sn01` (App Insights, workspace-based), `kv-quotes-sn01` (Key Vault, RBAC), action group `ag-quotes-sn01` (email) and alert `quotes-slow-post`.

KQL:

```kusto
// the 10 slowest requests in the last hour
requests
| where timestamp > ago(1h)
| top 10 by duration desc
| project timestamp, name, resultCode, duration, operation_Id

// one request end to end: the server span, EF/HTTP dependencies and its log lines
union requests, dependencies, traces
| where operation_Id == "<trace id from the Serilog line>"
| order by timestamp asc

// logs by a structured property
traces
| where timestamp > ago(15m)
| where message has "Created quote"
| project timestamp, message, QuoteId = tostring(customDimensions.QuoteId)
```

Alert `quotes-slow-post`: a log search alert, evaluated every 5 min over a 5 min window, severity 2, which emails the action group. There are two rules with this name, one per App Insights resource: the one in `rg-quotes-dev` watches `appi-quotes-sn01` (data from local runs), and the one in `rg-quotes-api-dev` watches `appi-nf2jrcycpza5w` (data from the app deployed on Azure Container Apps). Both use the action group `ag-quotes-sn01`, so delete the new rule or give it its own action group before deleting `rg-quotes-dev`. Each fires when this query returns a row:

```kusto
requests
| where name startswith 'POST /api/quotes'
| summarize AvgMs = avg(duration), Count = count()
| where AvgMs > 500
```

Only things that need someone to act get an alert; everything else is a query or a dashboard. The distro samples by rate by default, so during a burst some individual requests are missing, while `count()` and `avg()` stay correct because each kept item carries its sample count.

## Resilience

The API's one outbound HTTP call of its own is the Entra JwtBearer handler downloading OIDC metadata and JWKS keys from `login.microsoftonline.com`. It goes through the named client `entra-oidc` (`Extensions/ResilienceExtensions.cs`, `builder.Services.AddResilientHttpClients(...)`), which has a `Microsoft.Extensions.Http.Resilience` (Polly 8) pipeline. `AuthExtensions` sets it as the Entra scheme's `Backchannel`. Key Vault and App Insights use the Azure SDK's own retry.

Strategies, outermost first (Polly runs the first one added as the outermost):

| Strategy | Setting (`"Resilience"` in `appsettings.json`) | Does |
| -------- | ---------------------------------------------- | ---- |
| Bulkhead | `MaxConcurrentRequests` 10, `QueueLimit` 0 | at most 10 calls at once; an extra call fails at once with `RateLimiterRejectedException`, logged by Polly (Error) |
| Total timeout | `TotalTimeout` `00:00:10` | caps the whole call, retries included |
| Retry | `MaxRetryAttempts` 3, `RetryBaseDelay` `00:00:01` | exponential backoff with jitter on 5xx, 408, 429, `HttpRequestException`, attempt timeout; logs `Retry {Attempt} for {Client} after {Delay}ms: {Outcome}` (Warning) |
| Circuit breaker | `FailureRatio` 0.5, `SamplingDuration` `00:00:30`, `MinimumThroughput` 10, `BreakDuration` `00:00:15` | opens at 50% failures in 30 s; logs opened (Error), half-open (Warning) and closed (Information). It goes half-open on the first call after the break |
| Attempt timeout | `AttemptTimeout` `00:00:03` | caps one attempt, so a hung call is retried; logs a Warning |

`ResilienceOptionsValidator` checks the section at startup (positive values, `QueueLimit >= 0`, `AttemptTimeout < TotalTimeout`, `MinimumThroughput >= 2`). After the last retry the final 5xx or exception goes back to JwtBearer, and Polly's telemetry logs the failed attempt at Error, so nothing is swallowed. Logs carry only the status code or exception type, never the URL or body.

**Known limits (what would break this):**

- An open breaker blocks every Entra login for `BreakDuration`, even if Entra recovers sooner.
- Up to 4 calls per request add load to a dependency that's already struggling.
- With our own `Backchannel`, JwtBearer's `BackchannelTimeout` (1 min) and 10 MB response cap no longer apply. `HttpClient`'s 100 s default remains, so the 10 s `TotalTimeout` is the real limit.
- The default `MinimumThroughput` (100) would never trip on a metadata endpoint, hence 10.
- The bulkhead and breaker state are in memory, so each instance has its own: 3 replicas allow 30 calls at once.

## Tests

Four test projects, from fast to slow (the testing pyramid). The honest split by test count is in [`testing-strategy.md`](testing-strategy.md).

| Project                    | Kind        | What it tests                                                       | Tools                                  |
| -------------------------- | ----------- | ------------------------------------------------------------------- | -------------------------------------- |
| `Quotes.Tests.Domain`      | Domain      | `Collection` and `Quote` rules. No database, no fixtures, no mocks | xUnit (plain asserts)                  |
| `Quotes.Tests.Unit`        | Unit        | One class at a time: factories, options validators, `TokenService`, refresh-token rotation and reuse detection, the `entra-oidc` resilience pipeline, the list cache (one shared load, invalidation), the background cleanup worker (draining, errors, retry, shutdown limit), the outbox (saved with the delete, retries, a failed save after the publish), the Service Bus publisher and handlers (repeats, failures, dead-lettering), the proxy Function (routes, which token and cookie are sent, errors) | xUnit, FluentAssertions, NSubstitute, `FakeClock`, `SequenceHandler`, SQLite `:memory:` |
| `Quotes.Tests.Integration` | Integration | The real app over HTTP: every endpoint (success and failure, 401 vs 403, ProblemDetails), auth, policies, refresh, cancellation, migrations, isolation, tracing, `/health`. The endpoint tests run on SQLite and on real SQL Server 2022 | xUnit, `WebApplicationFactory`, `QuotesApiFactory`, Testcontainers (`mssql/server:2022`) |
| `Quotes.Tests.E2E`         | E2E smoke   | Read-only checks against a deployed API. Skipped unless `QUOTES_E2E_BASE_URL` is set | xUnit, plain `HttpClient` |

```
dotnet test QuotesApi.slnx --filter "Category!=E2E"                        # what CI runs (Docker running for the SQL Server tests)
dotnet test tests/Quotes.Tests.Domain
dotnet test tests/Quotes.Tests.Unit --logger "console;verbosity=normal"
dotnet test tests/Quotes.Tests.Unit --filter ResilienceExtensionsTests --logger "console;verbosity=detailed"   # shows the retry, breaker and bulkhead log lines
dotnet test tests/Quotes.Tests.Integration --logger "console;verbosity=normal"   # needs Docker running
dotnet test tests/Quotes.Tests.Integration --filter "Db!=SqlServer"             # SQLite only, no Docker
dotnet test tests/Quotes.Tests.Integration --filter "Db=SqlServer"              # SQL Server only
$env:QUOTES_E2E_BASE_URL = "https://<your-api>"; dotnet test tests/Quotes.Tests.E2E   # smoke against a deployed API
```

The SQL Server tests need Docker (Docker Desktop on Windows). The first run pulls
`mcr.microsoft.com/mssql/server:2022-latest` (about 1.5 GB). Later runs reuse it.

Conventions in `Quotes.Tests.Unit`:

- One test class per production class, e.g. `RefreshTokenServiceTests` for `RefreshTokenService`.
- Names follow `Method_StateUnderTest_ExpectedBehavior`, e.g. `RotateAsync_ReusedRotatedToken_RevokesWholeFamily`.
- Every test has `// Arrange`, `// Act` and `// Assert` sections and builds everything it needs itself, with no constructor setup and no shared fields.
- `[Theory]` + `[InlineData]` for the same rule with several inputs.
- Time comes from the shared `tests/Shared/FakeClock.cs` (settable `UtcNow`, linked into Unit and Integration). `ITokenService` is an NSubstitute stub. `RefreshTokenService` tests each get their own SQLite in-memory database.
- HTTP resilience: `TestDoubles/SequenceHandler` replaces the network under the real pipeline (`ConfigurePrimaryHttpMessageHandler`) and returns status codes in order. `TestDoubles/TestOutputLoggerProvider` records log lines for asserts and echoes them to the test output. `RetryBaseDelay` is shrunk to 10 ms, so retries take milliseconds.

How `Quotes.Tests.Integration` works:

- `QuotesApiFactory` (an abstract `WebApplicationFactory<Program>` subclass) boots the real app in memory and swaps only two things: the database and `IClock`. Routing, auth, policies, model binding, EF Core, migrations and ProblemDetails all stay real. Two subclasses pick the database:
  - `SqliteQuotesApiFactory`: a temporary SQLite file per factory, deleted on dispose. Requests and the background worker each open their own connection; one shared in-memory connection gave `database is locked`. It removes both `DbContextOptions<QuoteDbContext>` and `IDbContextOptionsConfiguration<QuoteDbContext>`, otherwise the app's `quotes.db` setting would still apply.
  - `SqlServerQuotesApiFactory`: a fresh `quotes_<guid>` database on the shared SQL Server container. It only sets `Database:Provider=SqlServer` and `ConnectionStrings:Quotes`. The app's own startup runs `MigrateAsync()` with the SQL Server migrations, and disposing the factory drops the database.
- `SqlServerContainerFixture` starts one SQL Server 2022 container per test run with Testcontainers and shares it through an xUnit collection fixture (`[Collection(SqlServerCollection.Name)]`). The port and the `sa` password are generated at runtime, so no secret is stored.
- The test classes are abstract with a `CreateFactory()` hook. `Sqlite/` and `SqlServer/` hold one-line subclasses tagged `[Trait("Db", "Sqlite" | "SqlServer")]`, so every `[Fact]` runs on both databases.
- The fake clock starts at the real current time. JwtBearer checks token expiry against real time, so a clock far from now would make every token fail with `401`.
- Every test creates its own factory (`await using var factory = CreateFactory();`), so each test has a fresh database and its own `HttpClient`. There's no `IClassFixture`, because that would share one database across a class. `IsolationTests` proves it on both databases.

**Database provider.** `Database:Provider` is `Sqlite` (default, `quotes.db`) or `SqlServer` (needs `ConnectionStrings:Quotes`). Each provider has its own context type and migrations: `QuoteDbContext` → `Migrations/`, `SqlServerQuoteDbContext` → `Migrations/SqlServer/`. After a model change, add a migration for **both**:

```
dotnet ef migrations add <Name> --context QuoteDbContext
dotnet ef migrations add <Name> --context SqlServerQuoteDbContext --output-dir Migrations/SqlServer
```
- Older auth/policy tests (`Auth/`, `Behavior/`) use `Infrastructure/TestAuth.cs` (own SQLite file per test) instead of `QuotesApiFactory`: same isolation, different helper. Merging the two is a later cleanup.
- Both helpers blank `ServiceBus:Namespace`, so tests never send to or read from a real namespace. `QuoteDeletedConsumer`, which connects the processors, therefore has no automated test.
- Helpers: `CreateUserAsync`, `CreateAuthedClient(user, scopes?)` (pass scopes to get a read-only token, for example), and `LoginAsync`.

## CI

`.github/workflows/ci.yml` runs two jobs on every push and on pull requests to `main`. `frontend` runs `npm ci`, the tests and the build in `frontend/quotes-web/`. `build-and-test` does the .NET side:

1. restore, `build --no-restore`, then `test --no-build --filter "Category!=E2E"` on `QuotesApi.slnx` with the TRX logger and `XPlat Code Coverage` (settings in `coverlet.runsettings`: only `[QuotesApi]*`; `Migrations/` and `Program.cs` excluded)
2. ReportGenerator merges the `coverage.cobertura.xml` files into `coverage-report/`
3. the `test-results` (TRX) and `coverage` (HTML) artifacts are uploaded, even when tests fail
4. the job fails if overall line coverage is below 80%
5. the job fails if line coverage of `QuotesApi.Auth.*` is below 80%

`.github/workflows/deploy-web.yml` runs the frontend tests and build and the .NET unit tests, then deploys the site and the proxy Function. The proxy (`QuotesProxy`) is not in the coverage gates, which measure only `QuotesApi`.

`.github/workflows/day1-orders-ci.yml` only runs when the Day 1 Orders exercise changes. Real numbers from the last local run: [`testing-strategy.md`](testing-strategy.md). To run the same thing locally (Docker running):

```
dotnet test QuotesApi.slnx --filter "Category!=E2E" --logger "trx;LogFileName=test-results.trx" --collect:"XPlat Code Coverage" --settings coverlet.runsettings
reportgenerator -reports:"tests/**/TestResults/**/coverage.cobertura.xml" -targetdir:coverage-report -reporttypes:"JsonSummary;HtmlInline"
```

`reportgenerator` is a global tool: `dotnet tool install --global dotnet-reportgenerator-globaltool`. Open `coverage-report/index.html`.

## Project structure

The app, under `src/QuotesApi/`; tests under `tests/`. The repo-level map is in the root [`README.md`](../README.md).

```
src/QuotesApi/
├── Program.cs                         # startup: registers services, migrates, maps endpoints + /health
├── QuotesApi.csproj                   # packages + container image settings (PublishContainer)
├── Data/QuoteDbContext.cs             # the model; SQLite migrations in Migrations/
├── Data/OutboxMessage.cs              # an event waiting to be published, saved with the delete
├── Data/ProcessedMessage.cs           # which message each subscription has already handled
├── Data/SqlServerQuoteDbContext.cs    # same model for SQL Server (Migrations/SqlServer/) + design-time factories
├── Extensions/InfrastructureExtensions.cs # Database:Provider picks Sqlite (default) or SqlServer
├── Extensions/CachingExtensions.cs    # HybridCache; Redis only when ConnectionStrings:Redis is set
├── Extensions/MessagingExtensions.cs  # ServiceBus:Namespace picks Service Bus or the in-memory queue (default)
├── Extensions/LoggingExtensions.cs    # UseCorrelationId(): CorrelationId in LogContext + X-Correlation-ID header; UseRequestLogging(): request line with CallerAppId
├── Extensions/TelemetryExtensions.cs  # AddTelemetry(): OTel tracing (ASP.NET Core, EF, HttpClient), OTLP if configured, Azure Monitor if a connection string is set
├── Extensions/ResilienceExtensions.cs # AddResilientHttpClients(): "entra-oidc" client with bulkhead, total timeout, retry, breaker, attempt timeout
├── Extensions/ResilienceOptions.cs    # "Resilience" config section (bulkhead, retry, breaker, timeouts)
├── Extensions/ResilienceOptionsValidator.cs # "Resilience" startup rules: positive values, QueueLimit >= 0, AttemptTimeout < TotalTimeout
├── Models/Quote.cs                    # database entity
├── Models/Collection.cs               # aggregate that guards its own rules; CollectionItem is its value object
├── Models/User.cs                     # login user (Email + BCrypt PasswordHash)
├── Models/RefreshToken.cs             # stored refresh token: hash, family, expiry, revoked/replaced
├── Dtos/QuoteDtos.cs                  # quote and collection responses; only the single quote carries ownerId
├── Caching/QuoteListCache.cs          # the shared public list: key, tag, counters
├── Repositories/                      # hide EF Core from the endpoints
├── BackgroundJobs/QuoteCleanupQueue.cs   # bounded in-memory queue of deleted quote ids
├── BackgroundJobs/QuoteCleanupService.cs # removes them from collections; drains on shutdown (20 s limit)
├── Messaging/                         # QuoteDeleted: outbox relay and dispatcher, publishers, Service Bus consumer, message handler
├── Middleware/GlobalExceptionHandler.cs # exceptions to ProblemDetails
├── Time/                              # IClock and SystemClock
├── Dtos/AuthDtos.cs                   # LoginRequest / LoginResponse (snake_case JSON)
├── Auth/JwtOptions.cs                 # "Jwt" config section + key check
├── Auth/JwtOptionsValidator.cs        # "Jwt" startup rules (IValidateOptions), reports every failure
├── Auth/EntraOptions.cs               # "Entra" config section; Authority/Issuer built from the tenant
├── Auth/EntraOptionsValidator.cs      # "Entra" startup rules: TenantId and ClientId must be GUIDs
├── Auth/AuthSchemes.cs                # scheme names: LocalJwt, Entra, LocalOrEntra
├── Auth/TokenService.cs               # mints HS256 access tokens + opaque refresh tokens
├── Auth/RefreshTokenService.cs        # issue, rotate, revoke; reuse detection kills the family
├── Auth/EntraUserClaimsTransformation.cs # gives an Entra user a Users row and a user id
├── Auth/UserSeeder.cs                 # creates the dev login user from user-secrets
├── Auth/Policies.cs                   # policy names + scope names as constants
├── Auth/ClaimsPrincipalExtensions.cs  # C# 14 extension property user.UserId: "sub", or "oid" for Entra
├── Auth/QuoteOwnerRequirement.cs      # the rule "caller owns the quote" (marker only)
├── Auth/QuoteOwnerHandler.cs          # decides it: loads the quote via IQuoteRepository from DI
├── Auth/CollectionOwnerRequirement.cs # the rule "caller owns the collection" (marker only)
├── Auth/CollectionOwnerHandler.cs     # decides it: loads the collection via ICollectionRepository from DI
├── Endpoints/AuthEndpoints.cs         # POST /api/auth/login, /refresh, /logout (AllowAnonymous)
├── Endpoints/QuoteEndpoints.cs        # list, my quotes, one, create, delete; the list and one quote are public
├── Endpoints/CollectionEndpoints.cs   # collections; owner from the token, every endpoint names a policy
├── Extensions/AuthExtensions.cs       # two JwtBearer schemes, policy scheme by iss, fallback + authorization policies
src/QuotesProxy/
├── Program.cs                         # startup: ManagedIdentityCredential, HttpClient, options checks
├── ProxyFunctions.cs                  # the fourteen HTTP triggers and the token each one uses
├── QuotesApiForwarder.cs              # gets the token, calls the API, passes the auth cookie, maps failures to 502/504
├── QuotesApiClientExtensions.cs       # registers the HTTP client; it stores no cookies
├── UpstreamToken.cs                   # which token a call sends: managed identity, signed-in user or none
└── QuotesApiOptions.cs                # "QuotesApi" config section (BaseUrl, ClientId)
tests/
├── Shared/FakeClock.cs                # the one FakeClock (IClock, settable UtcNow), linked into Unit + Integration
├── Quotes.Tests.Domain/               # Collection and Quote rules: no database, no fixtures
├── Quotes.Tests.Unit/
│   ├── TestDoubles/SequenceHandler.cs # fake network: status codes in order, counts calls
│   ├── TestDoubles/TestOutputLoggerProvider.cs # captures log lines, echoes them to xUnit output
│   ├── Extensions/                    # resilience pipeline, options validators, infrastructure/telemetry wiring
│   ├── Models/                        # QuoteTests, UserTests, RefreshTokenTests
│   ├── Caching/                       # the list cache
│   ├── Configuration/, Data/, Middleware/ # config order, options lifetimes, the EF model, 409 on a conflict
│   ├── BackgroundJobs/                # the cleanup worker: draining, errors, retry, shutdown limit
│   ├── Messaging/                     # outbox dispatcher and relay, publishers, handlers, repeated messages, dead-lettering
│   ├── Repositories/                  # the delete and its outbox row are saved together
│   ├── Proxy/                         # the proxy Function: allowed routes, which token and cookie are sent, 502/504
│   └── Auth/                          # Jwt/Entra options validators, TokenService, RefreshTokenService
├── Quotes.Tests.Integration/
│   ├── Infrastructure/                # QuotesApiFactory (+ Sqlite / SqlServer), SQL Server container fixture, TestAuth, AuthCookie, migrations test
│   ├── Auth/                          # Entra path, 401/403, policies, refresh-token endpoints, EndpointPolicyGuardTests
│   ├── Behavior/                      # cancellation, clock-stamped data
│   ├── QuotesContractTests.cs, QuoteListCacheTests.cs, QuoteDeletedPublishingTests.cs
│   ├── QuotesEndpointsTests.cs, AuthEndpointsTests.cs, CollectionsEndpointsTests.cs, IsolationTests.cs, TracingTests.cs, HealthEndpointTests.cs
│   └── Sqlite/, SqlServer/            # run the abstract endpoint test classes on each database [Trait Db=...]
└── Quotes.Tests.E2E/                  # read-only smoke tests against QUOTES_E2E_BASE_URL (skipped when unset)
ops/docker-compose.otel.yml            # local Aspire dashboard (UI 18888, OTLP 4317/4318)
ops/docker-compose.redis.yml           # local Redis for the list cache
ops/loadtest/                          # k6 scripts and the seed for the cache measurements
```
