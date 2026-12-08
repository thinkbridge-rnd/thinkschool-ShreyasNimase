# Quotes API

A small REST API for storing and retrieving quotes, built for Day 1 of the
ThinkBridge Academy program. It uses ASP.NET Core 10 minimal APIs, EF Core
and SQLite.

## Requirements

- .NET 10 SDK
- `dotnet-ef` tool (`dotnet tool install --global dotnet-ef`)

## Run it

```
cd QuotesApi
dotnet run
```

The app applies EF Core migrations at startup, creating `quotes.db` on the
first run. The URL and port are printed in the console.

## Endpoints

| Method | Path                        | Description                                              | Success                 | Errors |
| ------ | --------------------------- | -------------------------------------------------------- | ----------------------- | ------ |
| GET    | `/api/quotes?page=N&size=N` | List quotes (defaults: page 1, size 10, max 100)         | 200                     | 400    |
| POST   | `/api/quotes`               | Create a quote. Body: `{"author": "...", "text": "..."}` | 201 + `Location` header | 400    |
| GET    | `/api/quotes/{id}`          | Get one quote                                            | 200                     | 404    |
| DELETE | `/api/quotes/{id}`          | Delete a quote                                           | 204                     | 404    |

Validation rules: `author` and `text` are required; author max 100 characters,
text max 1000. `page` must be 1 or more, and `size` must be between 1 and 100.
Errors use the standard `ProblemDetails` / `ValidationProblemDetails` format.

### Example

```
curl.exe -i -X POST http://localhost:5011/api/quotes -H "Content-Type: application/json" -d "@good.json"
```

## Project structure

```
QuotesApi/
├── Program.cs                         # startup: registers services, migrates, maps endpoints
├── Models/Quote.cs                    # database entity
├── Dtos/QuoteDtos.cs
```
