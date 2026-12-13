using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Endpoints;
using QuotesApi.Models;

namespace Quotes.Tests.Integration.Auth;

// Same idea as AuthorizationTests, for /api/collections:
// no token -> 401, wrong scope or not the owner -> 403, owner with quotes.write -> 2xx.
public class CollectionAuthorizationTests
{
    private static readonly CreateCollectionRequest NewCollection = new("Favourites");

    private static HttpClient ClientWithToken(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static HttpClient ClientFor(WebApplicationFactory<Program> factory, User user) =>
        ClientWithToken(factory, TestAuth.MintToken(factory.Services, user));

    // Creates a collection as this user and returns its id from Location ("/api/collections/{id}").
    private static async Task<int> CreateCollectionAs(WebApplicationFactory<Program> factory, User user)
    {
        var response = await ClientFor(factory, user).PostAsJsonAsync("/api/collections", NewCollection);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }

    // Adding an item needs a real quote, otherwise the endpoint answers 404.
    private static async Task<int> CreateQuoteAs(WebApplicationFactory<Program> factory, User user)
    {
        var response = await ClientFor(factory, user).PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }

    // ---- POST /api/collections: can-write-quotes ----

    [Fact]
    public async Task CreateCollection_WithoutToken_Returns401()
    {
        await using var factory = TestAuth.CreateFactory();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/collections", NewCollection);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateCollection_ReadOnlyScope_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var token = TestAuth.MintTokenWithScopes(factory.Services, user, Policies.ScopeRead);

        var response = await ClientWithToken(factory, token).PostAsJsonAsync("/api/collections", NewCollection);

        // Logged in (not 401), but the token doesn't grant quotes.write.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateCollection_WithToken_Returns201_OwnerIsCaller()
    {
        await using var factory = TestAuth.CreateFactory();
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");

        var response = await ClientFor(factory, user).PostAsJsonAsync("/api/collections", NewCollection);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // The owner comes from the token, not the body: it must be exactly the caller's id.
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(user.Id.ToString(), json.RootElement.GetProperty("ownerId").GetString());
    }

    // ---- POST/DELETE /api/collections/{id}/items: can-edit-own-collection ----

    [Fact]
    public async Task AddItem_ToSomeoneElsesCollection_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var bob = await TestAuth.AddUserAsync(factory.Services, "bob@test.local", "pw");
        var collectionId = await CreateCollectionAs(factory, ada);
        var quoteId = await CreateQuoteAs(factory, bob);

        // Bob is logged in and HAS quotes.write, but he doesn't own Ada's collection.
        var response = await ClientFor(factory, bob)
            .PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AddItem_ToOwnCollection_Returns200()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var collectionId = await CreateCollectionAs(factory, ada);
        var quoteId = await CreateQuoteAs(factory, ada);

        var response = await ClientFor(factory, ada)
            .PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AddItem_MissingCollection_Returns404_Not403()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var quoteId = await CreateQuoteAs(factory, ada);

        var response = await ClientFor(factory, ada)
            .PostAsJsonAsync("/api/collections/9999/items", new AddItemRequest(quoteId));

        // 403 would leak "it exists but isn't yours"; a missing collection is just 404.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemoveItem_FromSomeoneElsesCollection_Returns403()
    {
        await using var factory = TestAuth.CreateFactory();
        var ada = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var bob = await TestAuth.AddUserAsync(factory.Services, "bob@test.local", "pw");
        var collectionId = await CreateCollectionAs(factory, ada);
        var quoteId = await CreateQuoteAs(factory, ada);
        var add = await ClientFor(factory, ada)
            .PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        var response = await ClientFor(factory, bob)
            .DeleteAsync($"/api/collections/{collectionId}/items/{quoteId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
