# 0001: SQLite locally, SQL Server in Azure and in integration tests

**Status:** Accepted

## Context
The API started on SQLite: zero setup, a file next to the app. In Azure Container Apps a container's disk is lost on
restart, so SQLite data would vanish. We also wanted tests to catch problems that only show up on the real database
(provider-specific migrations, SQL translation, retries).

## Decision
- `Database:Provider` selects the database: `Sqlite` (default) or `SqlServer`.
- Each provider has its own `DbContext` type and migration set (`Migrations/` and `Migrations/SqlServer/`).
- Azure runs on Azure SQL, reached with the app's managed identity (no database password to store).
- The same endpoint tests run on SQLite `:memory:` and on SQL Server 2022 in a Testcontainers container (tagged `Db=SqlServer`).

## Consequences
- Local development and most tests need no Docker and no server.
- A model change needs **two** migrations (one per context), or `MigrationsTests` fails.
- SQLite and SQL Server differ (for example time and collation behaviour), so a green SQLite run is not enough: that is why the SQL Server run exists.
- The SQL Server tests are the slowest part of CI and need Docker.
