using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    private const string Email = "ada@test.local";
    private const string Password = "right-pw";

    [Fact]
    public async Task Refresh_ReturnsNewPair_ThatWorks()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        var response = await RefreshAsync(client, r1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (access2, r2) = await ReadPairAsync(response);
        Assert.NotEqual(r1, r2);   // rotated: a brand-new refresh token

        // The new access token really works on a locked endpoint.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access2);
        var post = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReusedToken_RevokesWholeChain()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();

        // login -> R1, then the real user refreshes: R1 -> R2.
        var (_, r1) = await LoginAsync(client);
        var (_, r2) = await ReadPairAsync(await RefreshAsync(client, r1));

        // An attacker replays the stolen R1. It was already replaced, so this is reuse.
        var replay = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // The chain is dead: even the newest token, R2, no longer works. Everyone must log in again.
        var afterReuse = await RefreshAsync(client, r2);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);

        // And in the database, every token of the family is revoked.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var r2Hash = RefreshTokenService.Hash(r2);
        var familyId = (await db.RefreshTokens.SingleAsync(t => t.TokenHash == r2Hash)).FamilyId;
        var family = await db.RefreshTokens.Where(t => t.FamilyId == familyId).ToListAsync();

        Assert.Equal(2, family.Count);                          // R1 and R2
        Assert.All(family, t => Assert.NotNull(t.RevokedAt));
    }

    // Documents a KNOWN LIMIT, not a bug to fix here. Revoking a refresh chain stops new access
    // tokens, but an access token already issued is a self-contained signed JWT: the API checks its
    // signature and exp, never the database. So it keeps working until it expires (<= 15 min).
    // Closing this gap would need short lifetimes, a deny-list checked per request, or introspection.
    [Fact]
    public async Task AccessToken_StillWorks_AfterItsChainIsRevoked_UntilExpiry()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();

        var (access1, r1) = await LoginAsync(client);
        await RefreshAsync(client, r1);                       // R1 -> R2
        var replay = await RefreshAsync(client, r1);          // reuse: whole chain revoked
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // The access token from the revoked chain is still accepted.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access1);
        var post = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReuseInOneFamily_DoesNotTouchOtherLogins()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();

        var (_, phone) = await LoginAsync(client);     // family A
        var (_, laptop) = await LoginAsync(client);    // family B

        await RefreshAsync(client, phone);             // phone: A1 -> A2
        await RefreshAsync(client, phone);             // replay A1: kills family A only

        var laptopRefresh = await RefreshAsync(client, laptop);
        Assert.Equal(HttpStatusCode.OK, laptopRefresh.StatusCode);
    }

    [Fact]
    public async Task Logout_ThenRefresh_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(r1));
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
        await TestAuth.AddUserAsync(factory.Services, Email, Password);
        var client = factory.CreateClient();
        var (_, r1) = await LoginAsync(client);

        clock.UtcNow = clock.UtcNow.AddDays(8);   // refresh tokens live 7 days

        var response = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_UnknownToken_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await RefreshAsync(factory.CreateClient(), "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_MissingToken_Returns400()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await RefreshAsync(factory.CreateClient(), null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- helpers ----

    private static async Task<(string Access, string Refresh)> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadPairAsync(response);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));

    // Read the raw snake_case JSON, like AuthTests does, so the wire contract is what's tested.
    private static async Task<(string Access, string Refresh)> ReadPairAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        return (root.GetProperty("access_token").GetString()!, root.GetProperty("refresh_token").GetString()!);
    }
}
