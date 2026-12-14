using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Models;

namespace Quotes.Tests.Integration.Auth;

// Authorization = "can they?". Every token here is VALID, so authentication always passes;
// what changes is whether the policy lets the request through (2xx) or not (403).
public class AuthorizationTests
{
    private static readonly CreateQuoteRequest NewQuote = new("Ada", "Hello");

    private static HttpClient ClientWithToken(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // Creates a quote as this user (normal token = read + write) and returns its id from Location.
    private static async Task<int> CreateQuoteAs(WebApplicationFactory<Program> factory, User user)
    {
        var client = ClientWithToken(factory, TestAuth.MintToken(factory.Services, user));
        var response = await client.PostAsJsonAsync("/api/quotes", NewQuote);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Location is "/api/quotes/{id}".
        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }

    // ---- Claim-based policy: can-write-quotes ----

    [Fact]
    public async Task Post_WithReadOnlyScope_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user, Policies.ScopeRead);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", NewQuote);

        // Logged in (not 401), but the token doesn't grant quotes.write.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithNoScopes_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", NewQuote);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithWriteScope_Returns201()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user, Policies.ScopeRead, Policies.ScopeWrite);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", NewQuote);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- Custom requirement: can-delete-own-quote ----

    [Fact]
    public async Task Delete_OwnQuote_Returns204()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var id = await CreateQuoteAs(factory, ada);

        var response = await ClientWithToken(factory, TestAuth.MintToken(factory.Services, ada))
            .DeleteAsync($"/api/quotes/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_SomeoneElsesQuote_Returns403_AndQuoteStays()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var bob = await TestAuth.AddUserAsync(factory.Services, "bob@test.local", "pw");
        var id = await CreateQuoteAs(factory, ada);

        // Bob is logged in and HAS quotes.write, but he doesn't own this quote.
        var response = await ClientWithToken(factory, TestAuth.MintToken(factory.Services, bob))
            .DeleteAsync($"/api/quotes/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // The 403 must mean nothing happened: the quote is still there.
        var get = await factory.CreateClient().GetAsync($"/api/quotes/{id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task Delete_MissingQuote_Returns404_Not403()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");

        var response = await ClientWithToken(factory, TestAuth.MintToken(factory.Services, ada))
            .DeleteAsync("/api/quotes/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
