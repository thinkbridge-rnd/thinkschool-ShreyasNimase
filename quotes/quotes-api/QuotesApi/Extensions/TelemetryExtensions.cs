using System.Diagnostics;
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

        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("quotes-api"))
            .WithTracing(t =>
            {
                t.AddSource(SourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                // Only when configured, so tests and CI never try to reach a collector.
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    t.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
            });

        return services;
    }
}
