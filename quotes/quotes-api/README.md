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

`Jwt:Issuer`, `Jwt:Audience` and `Jwt:AccessTokenMinutes` (default 15) are in
`appsettings.json`. The app refuses to start if `Jwt:Key` is missing or shorter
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
Wrong email and wrong password both return the same `401`. The refresh token is
returned but not yet accepted anywhere (no `/refresh` endpoint yet).

| Request                       | Response                                                                    |
| ----------------------------- | --------------------------------------------------------------------------- |
| POST/DELETE without a token   | `401`, `WWW-Authenticate: Bearer`                                            |
| POST/DELETE with a valid token | `201` / `204`                                                               |
| POST/DELETE with an expired token | `401`, `WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at '...'"` |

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
├── Dtos/QuoteDtos.cs
├── Dtos/AuthDtos.cs                   # LoginRequest / LoginResponse (snake_case JSON)
├── Auth/JwtOptions.cs                 # "Jwt" config section + key check
├── Auth/TokenService.cs               # mints HS256 access tokens + opaque refresh tokens
├── Auth/UserSeeder.cs                 # creates the dev login user from user-secrets
├── Endpoints/AuthEndpoints.cs         # POST /api/auth/login
├── Extensions/AuthExtensions.cs       # AddAuthentication().AddJwtBearer(...) + AddAuthorization()
```
