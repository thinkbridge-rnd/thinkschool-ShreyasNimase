using System.Net;
using System.Net.Http.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Dtos;
using QuotesApi.Endpoints;

namespace Quotes.Tests.Integration;

// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
public abstract class CollectionsEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string Password = "test-password";

    [Fact]
    public async Task AddItem_ExistingAndMissingQuote_Returns200Then404()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);
        var quoteId = await CreateQuoteAsync(client);

        var create = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("Favourites"));
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var collectionId = IdFromLocation(create);

        var addExisting = await client.PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));
        var addMissing = await client.PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(999));

        addExisting.StatusCode.Should().Be(HttpStatusCode.OK);
        addMissing.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddItem_NotTheOwner_Returns403()
    {
        await using var factory = CreateFactory();
        var owner = await factory.CreateUserAsync("ada@test.local", Password);
        var other = await factory.CreateUserAsync("bob@test.local", Password);
        var ownerClient = factory.CreateAuthedClient(owner);
        var quoteId = await CreateQuoteAsync(ownerClient);
        var create = await ownerClient.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("Favourites"));
        var collectionId = IdFromLocation(create);

        var response = await factory.CreateAuthedClient(other)
            .PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static async Task<int> CreateQuoteAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return IdFromLocation(response);
    }

    private static int IdFromLocation(HttpResponseMessage response) =>
        int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
}
