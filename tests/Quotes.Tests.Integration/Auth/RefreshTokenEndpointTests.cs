using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Time;

namespace Quotes.Tests.Integration.Auth;

// A clock the test can move forward. FakeClock is read-only, so it can't simulate "8 days later".
public sealed class MutableClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}

public class RefreshTokenEndpointTests
{
    private const string _email = "ada@test.local";
    private const string _password = "right-pw";

    [Fact]
    public async Task Refresh_ReturnsNewPair_ThatWorks()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        var response = await RefreshAsync(client, r1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (access2, r2) = await ReadPairAsync(response);
        Assert.NotEqual(r1, r2);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access2);
        var post = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReusedToken_RevokesWholeChain()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();

        var (_, r1) = await LoginAsync(client);
        var (_, r2) = await ReadPairAsync(await RefreshAsync(client, r1));

        var replay = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        var afterReuse = await RefreshAsync(client, r2);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var r2Hash = RefreshTokenService.Hash(r2);
        var familyId = (await db.RefreshTokens.SingleAsync(t => t.TokenHash == r2Hash)).FamilyId;
        var family = await db.RefreshTokens.Where(t => t.FamilyId == familyId).ToListAsync();

        Assert.Equal(2, family.Count);
        Assert.All(family, t => Assert.NotNull(t.RevokedAt));
    }

    // Known limit: an already-issued access token stays valid until exp after revocation.
    [Fact]
    public async Task AccessToken_StillWorks_AfterItsChainIsRevoked_UntilExpiry()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();

        var (access1, r1) = await LoginAsync(client);
        await RefreshAsync(client, r1);
        var replay = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access1);
        var post = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReuseInOneFamily_DoesNotTouchOtherLogins()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();

        var (_, phone) = await LoginAsync(client);
        var (_, laptop) = await LoginAsync(client);

        await RefreshAsync(client, phone);
        await RefreshAsync(client, phone);

        var laptopRefresh = await RefreshAsync(client, laptop);
        Assert.Equal(HttpStatusCode.OK, laptopRefresh.StatusCode);
    }

    [Fact]
    public async Task Logout_ThenRefresh_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        var logout = await AuthCookie.LogoutAsync(client, r1);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var refresh = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_ExpiredToken_Returns401()
    {
        var clock = new MutableClock(DateTimeOffset.UtcNow);
        await using var factory = TestAuth.CreateFactory(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(clock);
        });
        await TestAuth.AddUserAsync(factory.Services, _email, _password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        clock.UtcNow = clock.UtcNow.AddDays(8);   // refresh tokens live 7 days

        var response = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_UnknownToken_Returns401AndClearsCookie()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await RefreshAsync(factory.CreateClient(), "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(AuthCookie.ReadToken(response));
    }

    [Fact]
    public async Task Refresh_NoCookie_Returns204()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await RefreshAsync(factory.CreateClient(), null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Logout_NoCookie_Returns204()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await AuthCookie.LogoutAsync(factory.CreateClient(), null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<(string Access, string Refresh)> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(_email, _password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadPairAsync(response);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken) =>
        AuthCookie.RefreshAsync(client, refreshToken);

    private static async Task<(string Access, string Refresh)> ReadPairAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (json.RootElement.GetProperty("access_token").GetString()!, AuthCookie.ReadToken(response));
    }
}
