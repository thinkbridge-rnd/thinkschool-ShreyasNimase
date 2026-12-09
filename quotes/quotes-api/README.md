# Quotes API

A small REST API for storing and retrieving quotes, built for Day 1 of the
ThinkBridge Academy program. It uses ASP.NET Core 10 minimal APIs, EF Core
and SQLite.

## Requirements

- .NET 10 SDK
- `dotnet-ef` tool (`dotnet tool install --global dotnet-ef`)

## Authentication setup (one time)

The API issues its own JWTs (HS256). The signing key and the seed user live in
user-secrets, never in the repo. From `QuotesApi/`:

```powershell
dotnet user-secrets init
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($b))   # 256-bit key
dotnet user-secrets set "SeedUser:Email" "admin@quotes.local"
dotnet user-secrets set "SeedUser:Password" "<choose one>"
```

`Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes` (default 15) and
`Jwt:RefreshTokenDays` (default 7) are in `appsettings.json`. The app refuses to start if `Jwt:Key` is missing or shorter
than 32 bytes. In Development, the seed user is created at startup if it does
not exist (password stored as a BCrypt hash).

## Run it

```
cd QuotesApi
dotnet run
```

The app applies EF Core migrations at startup, creating `quotes.db` on the
first run. The URL and port are printed in the console.

## Endpoints

| Method | Path                        | Auth      | Description                                              | Success                 | Errors   |
| ------ | --------------------------- | --------- | -------------------------------------------------------- | ----------------------- | -------- |
| POST   | `/api/auth/login`           | -         | Log in. Body: `{"email": "...", "password": "..."}`      | 200 + tokens            | 400, 401 |
| POST   | `/api/auth/refresh`         | -         | New token pair. Body: `{"refresh_token": "..."}`         | 200 + tokens            | 400, 401 |
| POST   | `/api/auth/logout`          | -         | Revoke a refresh token. Body: `{"refresh_token": "..."}` | 204                     | 400      |
| GET    | `/api/quotes?page=N&size=N` | -         | List quotes (defaults: page 1, size 10, max 100)         | 200                     | 400      |
| POST   | `/api/quotes`               | Bearer    | Create a quote. Body: `{"author": "...", "text": "..."}` | 201 + `Location` header | 400, 401 |
| GET    | `/api/quotes/{id}`          | -         | Get one quote                                            | 200                     | 404      |
| DELETE | `/api/quotes/{id}`          | Bearer    | Delete a quote                                           | 204                     | 401, 404 |

Validation rules: `author` and `text` are required; author max 200 characters,
text max 1000 (leading and trailing spaces are trimmed first). `page` must be 1 or more, and `size` must be between 1 and 100.
Errors use the standard `ProblemDetails` / `ValidationProblemDetails` format.

### Authentication

`POST /api/auth/login` returns an OAuth 2 style token response:

```json
{ "access_token": "eyJ...", "refresh_token": "...", "expires_in": 900 }
```

Send the access token on POST and DELETE: `Authorization: Bearer <access_token>`.
Wrong email and wrong password both return the same `401`. When the access token
expires, trade the refresh token for a new pair at `POST /api/auth/refresh`.

| Request                       | Response                                                                    |
| ----------------------------- | --------------------------------------------------------------------------- |
| POST/DELETE without a token   | `401`, `WWW-Authenticate: Bearer`                                            |
| POST/DELETE with a valid token | `201` / `204`                                                               |
| POST/DELETE with an expired token | `401`, `WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at '...'"` |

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
| Valid, active token                          | `200` + new `access_token` and `refresh_token` |
| Unknown, expired or logged-out token         | `401`    |
| Already-rotated token (reuse)                | `401`, whole family revoked, `SECURITY` warning logged |
| Missing `refresh_token`                      | `400`    |

Invalid and reuse both return a plain `401`, so the caller can't tell why it
failed. Logout returns `204` even for an unknown token, so it can be repeated
safely and doesn't reveal which tokens exist.

**Known limits (what would break this):**

- Two refreshes sent at the same moment with the same token can both pass the
  checks, or the second can look like reuse and log the user out. A database
  concurrency check or a short grace period would fix it.
- Access tokens stay valid for up to 15 minutes after logout or family
  revocation, because they are stateless JWTs.
- The `RefreshTokens` table grows forever; expired rows need a cleanup job.

### Example

```powershell
# login.json = {"email":"...","password":"..."}  (git-ignored)
$token = (Invoke-RestMethod -Method Post -Uri http://localhost:5011/api/auth/login -ContentType "application/json" -InFile login.json).access_token
curl.exe -i -X POST http://localhost:5011/api/quotes -H "Authorization: Bearer $token" -H "Content-Type: application/json" -d "@good.json"
```

## Project structure

```
QuotesApi/
├── Program.cs                         # startup: registers services, migrates, maps endpoints
├── Models/Quote.cs                    # database entity
├── Models/User.cs                     # login user (Email + BCrypt PasswordHash)
├── Models/RefreshToken.cs             # stored refresh token: hash, family, expiry, revoked/replaced
├── Dtos/QuoteDtos.cs
├── Dtos/AuthDtos.cs                   # LoginRequest / LoginResponse / RefreshRequest (snake_case JSON)
├── Auth/JwtOptions.cs                 # "Jwt" config section + key check
├── Auth/TokenService.cs               # mints HS256 access tokens + opaque refresh tokens
├── Auth/RefreshTokenService.cs        # issue, rotate, revoke; reuse detection kills the family
├── Auth/UserSeeder.cs                 # creates the dev login user from user-secrets
├── Endpoints/AuthEndpoints.cs         # POST /api/auth/login, /refresh, /logout
├── Extensions/AuthExtensions.cs       # AddAuthentication().AddJwtBearer(...) + AddAuthorization()
```
