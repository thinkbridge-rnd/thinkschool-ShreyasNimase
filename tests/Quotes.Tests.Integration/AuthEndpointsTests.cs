using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
public abstract class AuthEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string Email = "ada@test.local";
    private const string Password = "right-pw";

    [Fact]
    public async Task Login_ValidCredentials_Returns200WithTokenPair()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(Email, Password);
        var client = factory.CreateClient();

        var response = await QuotesApiFactory.LoginAsync(client, Email, Password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var (access, refresh) = await ReadPairAsync(response);
        access.Should().NotBeNullOrWhiteSpace();
        refresh.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(Email, Password);
        var client = factory.CreateClient();

        var response = await QuotesApiFactory.LoginAsync(client, Email, "wrong-pw");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_EmptyBody_Returns400ValidationProblem()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsync("/api/auth/login",
            new StringContent("{}", Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("email", out _).Should().BeTrue();
        errors.TryGetProperty("password", out _).Should().BeTrue();
    }

    [Fact]
    public async Task RefreshThenLogout_ValidChain_RotatesThenRevokes()
    {
        await using var factory = CreateFactory();
        await factory.CreateUserAsync(Email, Password);
        var client = factory.CreateClient();
        var (_, r1) = await ReadPairAsync(await QuotesApiFactory.LoginAsync(client, Email, Password));

        // refresh: R1 -> R2 (a brand-new token)
        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(r1));
        refresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var (_, r2) = await ReadPairAsync(refresh);
        r2.Should().NotBe(r1);

        // logout revokes R2
        var logout = await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(r2));
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // so R2 can no longer be used
        var afterLogout = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(r2));
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // Read the raw snake_case JSON, so the wire contract is what's tested.
    private static async Task<(string Access, string Refresh)> ReadPairAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        return (root.GetProperty("access_token").GetString()!, root.GetProperty("refresh_token").GetString()!);
    }
}
