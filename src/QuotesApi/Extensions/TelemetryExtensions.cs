using System.Diagnostics;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace QuotesApi.Extensions;

public static class TelemetryExtensions
{
    public const string SourceName = "QuotesApi";

    public static readonly ActivitySource Source = new(SourceName);

    public static IServiceCollection AddTelemetry(
        this IServiceCollection services, IConfiguration configuration)
    {
        var otlpEndpoint = configuration["OpenTelemetry:OtlpEndpoint"];
        var appInsightsConnection = configuration["ApplicationInsights:ConnectionString"];

        var otel = services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("quotes-api"))
            .WithMetrics(m => m.AddMeter(SourceName))
            .WithTracing(t =>
            {
                t.AddSource(SourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    .AddHttpClientInstrumentation(o =>
                        o.FilterHttpRequestMessage = r => !IsAzureMonitorIngestion(r));

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    t.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
            });

        // Guarded: UseAzureMonitor throws at startup without a connection string.
        if (!string.IsNullOrWhiteSpace(appInsightsConnection))
            otel.UseAzureMonitor(o => o.ConnectionString = appInsightsConnection);

        return services;
    }

    // Tracing the exporter's own uploads would produce endless self-telemetry.
    public static bool IsAzureMonitorIngestion(HttpRequestMessage request) =>
        request.RequestUri?.Host.EndsWith(".applicationinsights.azure.com", StringComparison.OrdinalIgnoreCase) == true;
}
