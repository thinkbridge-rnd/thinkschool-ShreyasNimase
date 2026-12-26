using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Data;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration.Auth;

public class AuthTests
{
    private static readonly CreateQuoteRequest _newQuote = new("Ada", "Hello");

    [Fact]
    public async Task Post_WithoutToken_Returns401_WithBearerChallenge()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    [Fact]
    public async Task Delete_WithoutToken_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await factory.CreateClient().DeleteAsync("/api/quotes/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutToken_StaysOpen()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await factory.CreateClient().GetAsync("/api/quotes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "right-pw");

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("ada@test.local", "wrong-pw"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_DeactivatedUser_Returns401()
    {
        // Arrange
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "right-pw");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
            var stored = await db.Users.FindAsync(user.Id);
            stored!.Deactivate();   // added above, so never null
            await db.SaveChangesAsync();
        }

        // Act
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("ada@test.local", "right-pw"));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("nobody@test.local", "any-pw"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ThenPost_Returns201()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "right-pw");
        var client = factory.CreateClient();

        // Email in different case and with spaces: login normalizes it like the seeder does.
        var login = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("  ADA@test.local ", "right-pw"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        // Check the raw JSON names, not the C# record, so the snake_case contract is really tested.
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var root = json.RootElement;
        var accessToken = root.GetProperty("access_token").GetString();
        Assert.False(string.IsNullOrEmpty(accessToken));
        Assert.False(string.IsNullOrEmpty(AuthCookie.ReadToken(login)));
        Assert.Equal(15 * 60, root.GetProperty("expires_in").GetInt32());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await client.PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithExpiredToken_Returns401_WithInvalidTokenHeader()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "right-pw");

        var anHourAgo = new FakeClock(DateTimeOffset.UtcNow.AddHours(-1));
        var expired = TestAuth.MintToken(factory.Services, user, anHourAgo);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired);
        var response = await client.PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = response.Headers.WwwAuthenticate.ToString();
        Assert.Contains("Bearer", challenge);
        Assert.Contains("error=\"invalid_token\"", challenge);
        Assert.Contains("expired", challenge);
    }
}
