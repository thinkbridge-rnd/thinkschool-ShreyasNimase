using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace QuotesApi.Extensions;

public static class ResilienceExtensions
{
    public const string EntraBackchannel = "entra-oidc";

    public static IServiceCollection AddResilientHttpClients(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ResilienceOptions>()
            .Bind(configuration.GetSection(ResilienceOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ResilienceOptions>, ResilienceOptionsValidator>();

        services.AddHttpClient(EntraBackchannel)
            .AddResilienceHandler("default", (b, ctx) =>
            {
                var o = ctx.ServiceProvider.GetRequiredService<IOptions<ResilienceOptions>>().Value;
                var log = ctx.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("QuotesApi.Resilience");

                // Polly runs outermost first: total timeout first, per-attempt timeout last (lesson order would make 10 s per attempt).
                b.AddTimeout(o.TotalTimeout)
                 .AddRetry(Idempotent(new HttpRetryStrategyOptions
                 {
                     MaxRetryAttempts = o.MaxRetryAttempts,
                     BackoffType = DelayBackoffType.Exponential,
                     UseJitter = true,
                     Delay = o.RetryBaseDelay,
                     OnRetry = a =>
                     {
                         log.LogWarning("Retry {Attempt} for {Client} after {Delay}ms: {Outcome}",
                             a.AttemptNumber + 1, EntraBackchannel, a.RetryDelay.TotalMilliseconds, Describe(a.Outcome));
                         return default;
                     },
                 }))
                 .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                 {
                     FailureRatio = o.FailureRatio,
                     SamplingDuration = o.SamplingDuration,
                     MinimumThroughput = o.MinimumThroughput,
                     BreakDuration = o.BreakDuration,
                     OnOpened = a =>
                     {
                         log.LogError("Circuit opened for {Client} for {BreakSeconds}s: {Outcome}",
                             EntraBackchannel, a.BreakDuration.TotalSeconds, Describe(a.Outcome));
                         return default;
                     },
                     OnClosed = _ =>
                     {
                         log.LogInformation("Circuit closed for {Client}", EntraBackchannel);
                         return default;
                     },
                 })
                 .AddTimeout(new HttpTimeoutStrategyOptions
                 {
                     Timeout = o.AttemptTimeout,
                     OnTimeout = a =>
                     {
                         log.LogWarning("Attempt timed out for {Client} after {TimeoutMs}ms", EntraBackchannel, a.Timeout.TotalMilliseconds);
                         return default;
                     },
                 });
            });

        return services;
    }

    // Retrying POST/PUT/PATCH/DELETE could repeat a side effect (e.g. create a record twice), so only
    // idempotent calls (GET, HEAD, OPTIONS, TRACE) are retried. Today this client only downloads Entra
    // metadata (GETs); this keeps it safe if someone reuses the client for a write.
    private static HttpRetryStrategyOptions Idempotent(HttpRetryStrategyOptions options)
    {
        options.DisableForUnsafeHttpMethods();
        return options;
    }

    // Status code or exception type only: never the URL or body.
    private static string Describe(Outcome<HttpResponseMessage> outcome) =>
        outcome.Exception?.GetType().Name ?? $"HTTP {(int)outcome.Result!.StatusCode}";
}
