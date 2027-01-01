# Testing strategy

## The pyramid we aimed for, and the one we have

The target was roughly 70% domain/unit, 25% integration, 5% end-to-end. This is what the repo actually has
(test counts from the local run on 2027-01-01, `Category!=E2E` plus the E2E suite counted separately):

| Layer | Project | Tests | Share | Speed (measured locally) |
| --- | --- | ---: | ---: | --- |
| Domain | `Quotes.Tests.Domain` | 27 | 6% | about 60 ms total (sum of test times); each test 1–2 ms once warm |
| Unit | `Quotes.Tests.Unit` | 176 | 42% | about 5 s |
| Integration | `Quotes.Tests.Integration` | 208 | 50% | about 4 m (SQLite and SQL Server in Docker) |
| E2E smoke | `Quotes.Tests.E2E` | 5 | 1% | about 3 s against the live API; skipped without `QUOTES_E2E_BASE_URL` |

So it is about 49% domain/unit, 50% integration and 1% E2E: **heavier at the integration layer than planned.**
Two reasons, both on purpose:

1. Most of this API's risk is wiring, not logic: auth schemes, policies (401 vs 403), model binding, EF Core
   queries, migrations and ProblemDetails. Those only fail when the real pipeline runs, so they are tested
   through `WebApplicationFactory`.
2. The endpoint tests run twice, on SQLite and on real SQL Server 2022. That doubles the count for the same
   behaviour (72 of the 208 run on SQL Server).

We did not write extra tests only to hit 70/25/5. If the integration share keeps growing, the fix is to push
rules down into domain/unit tests, not to delete integration tests.

## What runs where

| Where | What | Why |
| --- | --- | --- |
| Your laptop, while coding | Domain + Unit (`dotnet test tests/Quotes.Tests.Unit`), or Integration with `--filter "Db!=SqlServer"` | Seconds, no Docker |
| Before pushing | `dotnet test QuotesApi.slnx --filter "Category!=E2E"` | Same as CI; needs Docker for the SQL Server tests |
| CI on every push and PR to `main` | Frontend tests and build; .NET everything except E2E, with coverage | `ci.yml`: build, test, TRX + coverage artifacts, 80% overall and 80% Auth line-coverage gates |
| Push to `main` or `day17-piece1-static-web-apps` | Frontend tests and build, .NET unit tests | `deploy-web.yml`: the site and the proxy Function deploy only if they pass |
| After a deploy | `Quotes.Tests.E2E` with `QUOTES_E2E_BASE_URL` set | Proves the deployed app answers. Read-only, so safe on a live environment |

E2E is excluded from the PR job (`--filter "Category!=E2E"`) because a PR has no deployed app to call. Without the
variable the E2E tests are skipped, not failed.

## CI time budget: under 5 minutes

| Step | Local measurement | Note |
| --- | --- | --- |
| Restore + build | about 1 m 40 s cold, about 12 s warm | |
| Domain + Unit | about 25 s with coverage, including start-up | |
| Integration | about 4 m 10 s with coverage | includes starting the SQL Server container and 72 SQL Server tests |
| Coverage merge + upload | not measured | |

A warm local run is just about 5 minutes, and a cold one is over the budget. **GitHub-hosted runner time has not been measured for the restructured repo yet**:
TODO: write the time of a recent `ci.yml` run here. If it is over 5 minutes, split the SQL Server tests
into their own parallel job first (they are tagged `Db=SqlServer`).

## Rules we follow

- Unit test names: `Method_StateUnderTest_ExpectedBehavior`, with Arrange / Act / Assert and `[Theory]` for cases.
- Each integration test builds its own factory, so each gets a fresh database and client; no shared state.
- One `FakeClock` (`tests/Shared/FakeClock.cs`) for time; no test reads the real clock except where JwtBearer itself does.
- Domain tests use plain xunit asserts and touch no database, fixture or mock. (FluentAssertions' first-call
  start-up cost was about 210 ms per test class, which dominated a suite whose tests take 1–2 ms.)
- A guard test (`EndpointPolicyGuardTests`) fails if a mutating endpoint has neither a policy nor `.AllowAnonymous()`.

## Coverage

Measured locally on 2027-01-01 with `coverlet.runsettings` (Migrations and `Program.cs` excluded) and ReportGenerator, SQL Server tests
included: **97.4% line coverage overall (913 of 937 lines), 100% for `QuotesApi.Auth` (108 of 108 lines)**. Almost all of the missing lines are
`QuoteDeletedConsumer` and its registration, which need a real Service Bus. CI enforces at least 80% for both. Excluding `Program.cs` is deliberate:
it is wiring that the integration tests start for real, but coverlet cannot attribute it. The proxy Function (`QuotesProxy`) has unit tests but is not measured.
