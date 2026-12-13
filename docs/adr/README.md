# Architecture decision records

Short notes on decisions that are hard to see from the code. One file each: context, decision, consequences.
Written during the Week 1 restructure (2026-12-13) from what the repo does today.

| # | Decision | Status |
| --- | --- | --- |
| [0001](0001-sqlite-to-sql-server.md) | SQLite locally, SQL Server in Azure and in integration tests | Accepted |
| [0002](0002-jwt-and-entra.md) | Our own JWTs plus Microsoft Entra as a second token issuer | Accepted |
| [0003](0003-rich-domain-model.md) | Rich domain model: rules live in `Quote` and `Collection` | Accepted |
| [0004](0004-central-package-management.md) | Central package management and build analyzers | Accepted |
