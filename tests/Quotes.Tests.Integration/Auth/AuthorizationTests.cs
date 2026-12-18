using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Models;

namespace Quotes.Tests.Integration.Auth;

public class AuthorizationTests
{
    private static readonly CreateQuoteRequest _newQuote = new("Ada", "Hello");

    private static HttpClient ClientWithToken(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<int> CreateQuoteAs(WebApplicationFactory<Program> factory, User user)
    {
        var client = ClientWithToken(factory, TestAuth.MintToken(factory.Services, user));
        var response = await client.PostAsJsonAsync("/api/quotes", _newQuote);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }

    [Fact]
    public async Task Post_WithReadOnlyScope_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user, Policies.ScopeRead);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithNoScopes_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_WithWriteScope_Returns201()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user, Policies.ScopeRead, Policies.ScopeWrite);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/quotes", _newQuote);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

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

        var response = await ClientWithToken(factory, TestAuth.MintToken(factory.Services, bob))
            .DeleteAsync($"/api/quotes/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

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
