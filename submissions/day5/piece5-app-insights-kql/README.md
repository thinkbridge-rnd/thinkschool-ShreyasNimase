# Day 5 Piece 5: Verify in App Insights with your first KQL

The deployed Quotes API now sends its OpenTelemetry traces to Application Insights (`appi-nf2jrcycpza5w`, created by azd in Piece 4). I sent traffic to the live app, ran the lesson's KQL, and saved it as the function `EndpointLatency`.

![EndpointLatency result in App Insights Logs](results.png)

## The bug: App Insights got nothing

azd passed the connection string to the container, but the app never started the exporter:

- `infra/resources.bicep` set the env var `APPLICATIONINSIGHTS_CONNECTION_STRING`
- `TelemetryExtensions.AddTelemetry` reads only `ApplicationInsights:ConnectionString` (on Day 4 it came from Key Vault, which isn't set up in Azure)
- so the guard around `UseAzureMonitor` was false, and no exporter was registered in prod

## The fix

One env var in `infra/resources.bicep`. `__` in an env var name becomes `:` in .NET config:

```bicep
{
  // App reads ApplicationInsights:ConnectionString; "__" becomes ":" in .NET config
  name: 'ApplicationInsights__ConnectionString'
  value: monitoring.outputs.applicationInsightsConnectionString
}
```

The value comes from the monitoring module's output, so the connection string never goes into Git. No C# or test changes.

## Commands

```powershell
az bicep build --file infra/main.bicep          # compiles cleanly
azd provision --preview                          # only quotes-api changes for real; nothing in thinkschool-rg
azd provision                                    # new revision quotes-api--0000001, Healthy
az containerapp show -n quotes-api -g rg-quotes-api-dev `
  --query "properties.template.containers[0].env[].name" -o tsv   # names only
.\traffic.ps1 -BaseUrl https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io
```

`traffic.ps1` sends 40 rounds of: `GET /health` (200), `GET /api/quotes` (200), `POST /api/quotes` with no token (401) and two unknown routes. That's 200 requests in 20 s.

The unknown routes return 401, not 404: `requests | summarize count() by name, resultCode` shows `GET /nope` and `GET /api/does-not-exist` only with 401. Routing finds no endpoint, but `UseAuthorization` still applies the `FallbackPolicy` (`RequireAuthenticatedUser`) to the anonymous request and challenges it, so it never gets as far as the 404.

## The query

[`endpoint-latency.kql`](endpoint-latency.kql), saved in Logs as the function `EndpointLatency` (category ThinkSchool). Running just `EndpointLatency` returns the same table (the screenshot).

| name | count_ | p50 (ms) | p99 (ms) |
| --- | --- | --- | --- |
| GET /api/quotes/ | 20 | 1.61 | 612.76 |
| GET /health | 41 | 1.47 | 307.49 |
| POST /api/quotes/ | 16 | 0.74 | 35.77 |
| GET /api/does-not-exist | 18 | 0.41 | 23.80 |
| GET /nope | 12 | 0.48 | 2.06 |

## Observation

`GET /api/quotes/` has the worst p99 (613 ms) but a p50 of only 1.6 ms. The slow tail is one request: the first call to the endpoint on the new revision (11:30:08). `GET /health` looks the same: 307 ms for the very first request after the revision started, then about 1 ms. With 20 rows, p99 is simply the slowest request, so here it measures cold start (JIT, EF Core building its model, the first SQLite query), not steady-state latency.

A second surprise: the counts. I sent 40 of each, but App Insights has 12–20 per endpoint (107 in total). `Azure.Monitor.OpenTelemetry.AspNetCore` 1.5.0 changed the default sampler to rate-limited, 5 traces per second (its CHANGELOG, "Breaking Changes"), and my script ran at about 10 per second. `itemCount` is 1 on every row, so `count()` shows what was kept, not what was served.

## What I learned

- In .NET config, `__` in an env var name maps to `:`. The standard `APPLICATIONINSIGHTS_CONNECTION_STRING` doesn't help when my own code guards on a different key, so "azd wired it up" didn't mean the app was using it.
- `requests` in App Insights groups by route template (`GET /api/quotes/`), not by raw URL, so `by name` gives one row per endpoint.
- A percentile needs enough samples to mean anything. On a fresh revision, p99 is the cold start.
- The exporter samples by default. Before trusting `count()`, check `sum(itemCount)` and the sampler settings.

## What would break this

- **An env var name mismatch** (the bug itself): rename either side, and the guard is false again. The app runs fine and sends nothing, with no error.
- **Ingestion delay and sampling**: rows take a few minutes to appear, so `ago(30m)` right after traffic undercounts. The default 5 traces/s sampler drops requests above that rate, and the counts don't scale them back up.
- **A new revision resets `/tmp`**: any env var change (like this one) or restart gives an empty database, and the first requests are cold, which inflates p99.
- **The saved function belongs to this App Insights resource**: `azd down` or a new azd environment creates a new `appi-...` without `EndpointLatency`. The `.kql` file in this folder is the copy that survives.
- **Route name changes**: renaming a route or its template (for example `api/v2/quotes`) starts a new `name`, so the `by name` grouping splits one endpoint's history into two rows.
