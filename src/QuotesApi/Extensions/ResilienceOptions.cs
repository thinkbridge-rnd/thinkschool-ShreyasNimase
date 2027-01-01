namespace QuotesApi.Extensions;

public sealed class ResilienceOptions
{
    public const string SectionName = "Resilience";

    public int MaxConcurrentRequests { get; init; } = 10;
    public int QueueLimit { get; init; }
    public int MaxRetryAttempts { get; init; } = 3;
    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromSeconds(1);
    public double FailureRatio { get; init; } = 0.5;
    public TimeSpan SamplingDuration { get; init; } = TimeSpan.FromSeconds(30);
    // Polly's default of 100 calls per window would never open the breaker for a metadata endpoint.
    public int MinimumThroughput { get; init; } = 10;
    public TimeSpan BreakDuration { get; init; } = TimeSpan.FromSeconds(15);
    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(3);
}
