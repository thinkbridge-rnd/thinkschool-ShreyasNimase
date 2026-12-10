using System.Diagnostics;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace QuotesApi.Extensions;

public static class TelemetryExtensions
{
    public const string SourceName = "QuotesApi";

    // Static is fine: listeners belong to each host's TracerProvider, so many test hosts are safe.
    public static readonly ActivitySource Source = new(SourceName);

    public static IServiceCollection AddTelemetry(
        this IServiceCollection services, IConfiguration configuration)
    {
        var otlpEndpoint = configuration["OpenTelemetry:OtlpEndpoint"];
        // From Key Vault secret "ApplicationInsights--ConnectionString" ("--" becomes ":").
        var appInsightsConnection = configuration["ApplicationInsights:ConnectionString"];

        var otel = services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("quotes-api"))
            .WithTracing(t =>
            {
                t.AddSource(SourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    .AddHttpClientInstrumentation(o =>
                        o.FilterHttpRequestMessage = r => !IsAzureMonitorIngestion(r));

                // Only when configured, so tests and CI never try to reach a collector.
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    t.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
            });

        // Same pipeline, so custom spans (rotate) go to App Insights too, plus metrics and logs.
        // Guarded: UseAzureMonitor throws at startup without a connection string, which would break every test host.
        if (!string.IsNullOrWhiteSpace(appInsightsConnection))
            otel.UseAzureMonitor(o => o.ConnectionString = appInsightsConnection);

        return services;
    }

    // The Azure Monitor exporter's own uploads (POST /v2.1/track). Tracing them would export spans
    // about exporting spans: a never-ending trickle of self-telemetry, noise in queries and extra cost.
    public static bool IsAzureMonitorIngestion(HttpRequestMessage request) =>
        request.RequestUri?.Host.EndsWith(".applicationinsights.azure.com", StringComparison.OrdinalIgnoreCase) == true;
}
