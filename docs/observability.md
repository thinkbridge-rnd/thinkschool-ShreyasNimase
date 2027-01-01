# Observability: logs, metrics, traces

Three kinds of signal, each good at a different question. They are tied together by the **trace ID**.

| | Answers | Bad at |
| --- | --- | --- |
| **Logs** | "What exactly happened in this one request?" Reasons, values, security events (for example "refresh token reuse detected for user 7") | Trends and totals; searching free text is slow and costly at volume |
| **Metrics** | "Is it healthy right now, and is it getting worse?" Rates, error ratios, p50/p99 latency, cheap to keep for a long time | Explaining *why*, or anything about one specific request |
| **Traces** | "Where did the time go inside this request?" A tree of spans: HTTP request, EF Core queries, outgoing HTTP calls | Long-term trends; a trace only exists if it was sampled and kept |

## How they are linked

- Every request gets a W3C trace ID from OpenTelemetry (`Activity.Current`).
- Serilog prints `{TraceId}` and `{SpanId}` on every log line (`appsettings.json` output template), so you can go
  from a log line to the trace, or from a slow trace to its log lines, with one ID.
- A separate `CorrelationId` (the ASP.NET request id) is also on each log line and returned to the caller in the
  `X-Correlation-ID` response header: that is what you ask a user for when they report a problem.
- Locally logs and traces share the trace ID in the Aspire dashboard (`ops/docker-compose.otel.yml`); in Azure they share
  it in Application Insights.

## What this app produces

- **Logs:** Serilog to the console with message templates (no string interpolation), levels per category in
  `appsettings.json`, handed on to OpenTelemetry so Azure Monitor receives them too.
- **Traces:** ASP.NET Core, EF Core and outgoing `HttpClient` calls, plus one custom span, `refresh-token.rotate`, tagged
  with the token family and an event when reuse is detected. Exported over OTLP to the Aspire dashboard when
  `OpenTelemetry:OtlpEndpoint` is set, and to Application Insights when `ApplicationInsights:ConnectionString` is set
  (it comes from Key Vault in Azure).
- **Metrics:** two custom counters, `quotes.list.requests` and `quotes.list.loads`, show how often the
  [list cache](quotes-api.md#cache) avoids the database. Application Insights derives request counts and
  durations from the same pipeline (`UseAzureMonitor`), and the saved KQL query `EndpointLatency` (p50/p99 per endpoint, in
  `submissions/day5/piece5-app-insights-kql/`) is how latency is read today.

## Which app called the API

For a request with a valid Entra token, the request log line carries `CallerAppId`, the calling app's application (client) ID.
For reads through the proxy it should be the Function identity's client ID, not its object (principal) ID.

Read it in the Container App's console logs. When checked on 2026-12-25, the API's request lines were not in Application Insights.

```kusto
ContainerAppConsoleLogs_CL
| where TimeGenerated > ago(1h) and ContainerAppName_s == "quotes-api"
| where Log_s has "RequestLoggingMiddleware" and Log_s has "CallerAppId"
| extend CallerAppId = extract(@"""CallerAppId"": ""([^""]+)""", 1, Log_s),
         Request = extract(@"(HTTP \S+ \S+ responded \d+)", 1, Log_s)
| project TimeGenerated, Request, CallerAppId
| order by TimeGenerated desc
```

The proxy Function's own logs go to Application Insights: filter on `cloud_RoleName =~ "func-quotes-proxy-sn01"`.

## When to use which

1. Alert fires or a user complains: start from **metrics** (what is slow or failing, since when).
2. Find an example request: take its **trace** (which span is slow: for example 52 sequential SQLite spans = an N+1; the
   worked example is in `submissions/day5/piece1-slow-endpoint/`).
3. Read the **logs** with the same trace ID for the reason (a validation failure, a security event, a retry warning).

## Things we do on purpose

- Never log tokens, passwords, secrets or request bodies. The retry/breaker logs use only the status code or the exception type.
- The Azure Monitor exporter's own uploads are filtered from tracing, otherwise spans about exporting spans pile up.
- No telemetry exporter starts unless it is configured, so tests and CI never contact a collector.
