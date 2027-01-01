using Microsoft.Extensions.Options;

namespace QuotesApi.Extensions;

// Polly only checks these when the pipeline is built (first Entra call); this fails at startup instead.
public sealed class ResilienceOptionsValidator : IValidateOptions<ResilienceOptions>
{
    public ValidateOptionsResult Validate(string? name, ResilienceOptions o)
    {
        var failures = new List<string>();

        if (o.MaxConcurrentRequests < 1)
            failures.Add("Resilience:MaxConcurrentRequests must be at least 1.");
        if (o.QueueLimit < 0)
            failures.Add("Resilience:QueueLimit must not be negative.");
        if (o.MaxRetryAttempts < 1)
            failures.Add("Resilience:MaxRetryAttempts must be at least 1.");
        if (o.RetryBaseDelay <= TimeSpan.Zero)
            failures.Add("Resilience:RetryBaseDelay must be positive.");
        if (o.FailureRatio is <= 0 or > 1)
            failures.Add("Resilience:FailureRatio must be greater than 0 and at most 1.");
        if (o.SamplingDuration <= TimeSpan.Zero)
            failures.Add("Resilience:SamplingDuration must be positive.");
        if (o.MinimumThroughput < 2)
            failures.Add("Resilience:MinimumThroughput must be at least 2.");
        if (o.BreakDuration <= TimeSpan.Zero)
            failures.Add("Resilience:BreakDuration must be positive.");
        if (o.AttemptTimeout <= TimeSpan.Zero)
            failures.Add("Resilience:AttemptTimeout must be positive.");
        if (o.AttemptTimeout >= o.TotalTimeout)
            failures.Add("Resilience:AttemptTimeout must be less than TotalTimeout.");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
