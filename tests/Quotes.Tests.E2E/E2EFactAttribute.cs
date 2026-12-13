namespace Quotes.Tests.E2E;

// A [Fact] that is skipped (not failed) when QUOTES_E2E_BASE_URL is not set, so `dotnet test` on a
// laptop or in the PR job never needs a deployed API. Also tagged Category=E2E for filtering.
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
