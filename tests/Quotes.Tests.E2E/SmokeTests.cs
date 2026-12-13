using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Quotes.Tests.E2E;

// Read-only smoke checks against a deployed API. They never write data, so they are safe to point at
// a live environment. Run: set QUOTES_E2E_BASE_URL=https://... then `dotnet test --filter Category=E2E`.
[Trait("Category", "E2E")]
public class SmokeTests : IDisposable
{
    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri((Environment.GetEnvironmentVariable(E2EFactAttribute.BaseUrlVariable)
                               ?? "http://localhost").TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromSeconds(30),
    };

    public void Dispose() => _http.Dispose();

    [E2EFact]
    public async Task Health_Always_ReturnsHealthy()
    {
        var response = await _http.GetAsync("health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [E2EFact]
    public async Task GetQuotes_Anonymous_ReturnsOkWithJson()
    {
        var response = await _http.GetAsync("api/quotes?page=1&size=5");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    [E2EFact]
    public async Task PostQuote_WithoutToken_Returns401WithBearerChallenge()
    {
        // Rejected before any data is touched, so this proves auth is on without writing anything.
        var response = await _http.PostAsJsonAsync("api/quotes", new { author = "x", text = "y" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Should().Contain(h => h.Scheme == "Bearer");
    }

    [E2EFact]
    public async Task Login_WrongCredentials_Returns401()
    {
        var response = await _http.PostAsJsonAsync("api/auth/login",
            new { email = "nobody@example.invalid", password = "not-a-real-password" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [E2EFact]
    public async Task GetQuote_Missing_Returns404ProblemDetails()
    {
        var response = await _http.GetAsync("api/quotes/2147483647");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.TryGetProperty("status", out var status).Should().BeTrue("errors are ProblemDetails");
        status.GetInt32().Should().Be(404);
    }
}
