namespace Quotes.Tests.E2E;

// Skipped, not failed, when QUOTES_E2E_BASE_URL is unset; tagged Category=E2E.
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2EFactAttribute : FactAttribute
{
    public const string BaseUrlVariable = "QUOTES_E2E_BASE_URL";

    public E2EFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BaseUrlVariable)))
            Skip = $"Set {BaseUrlVariable} (e.g. https://my-api.example.com) to run the E2E smoke tests.";
    }
}
