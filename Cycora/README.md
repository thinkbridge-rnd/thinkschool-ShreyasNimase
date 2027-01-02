# Cycora

Self-service subscription billing: a modular monolith with clean architecture.
It is separate from the Quotes API in the same repository.

Design: [docs/design.md](docs/design.md)

## Run

From the repository root:

```
dotnet build Cycora/Cycora.slnx
dotnet test Cycora/Cycora.slnx
dotnet run --project Cycora/src/Cycora.Api
dotnet run --project Cycora/src/Cycora.Worker
```

The API listens on `http://localhost:5021` and has one endpoint, `/health`.

This is a scaffold: there is no billing code or tests yet.
