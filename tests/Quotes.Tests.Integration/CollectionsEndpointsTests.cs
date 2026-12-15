using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Auth;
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
    public async Task CreateCollection_NameTooShort_Returns400ValidationProblemOnName()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("ab"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("name", out var nameErrors).Should().BeTrue();
        nameErrors[0].GetString().Should().Contain("Name");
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

    [Fact]
    public async Task GetById_Owner_Returns200WithQuotesInAddedOrder()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);
        var first = await CreateQuoteAsync(client, "First");
        var second = await CreateQuoteAsync(client, "Second");
        var deleted = await CreateQuoteAsync(client, "Deleted");
        var collectionId = await CreateCollectionAsync(client);
        foreach (var quoteId in new[] { second, deleted, first })
        {
            factory.Clock.UtcNow = factory.Clock.UtcNow.AddSeconds(1);   // distinct AddedAt, so the order is testable
            (await client.PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId)))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }
        (await client.DeleteAsync($"/api/quotes/{deleted}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await client.GetAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<CollectionResponse>();
        body!.Id.Should().Be(collectionId);
        body.Name.Should().Be("Favourites");
        body.Quotes.Select(q => q.Id).Should().Equal(second, first);
    }

    [Fact]
    public async Task GetById_ReadOnlyToken_Returns200()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var collectionId = await CreateCollectionAsync(factory.CreateAuthedClient(user));
        var readOnly = factory.CreateAuthedClient(user, Policies.ScopeRead);

        // Act
        var response = await readOnly.GetAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<CollectionResponse>();
        body!.Quotes.Should().BeEmpty();
    }

    [Fact]
    public async Task GetById_MissingCollection_Returns404()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.GetAsync("/api/collections/999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_NotTheOwner_Returns403()
    {
        // Arrange
        await using var factory = CreateFactory();
        var owner = await factory.CreateUserAsync("ada@test.local", Password);
        var other = await factory.CreateUserAsync("bob@test.local", Password);
        var collectionId = await CreateCollectionAsync(factory.CreateAuthedClient(owner));

        // Act
        var response = await factory.CreateAuthedClient(other).GetAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetById_NoToken_Returns401()
    {
        // Arrange
        await using var factory = CreateFactory();
        var owner = await factory.CreateUserAsync("ada@test.local", Password);
        var collectionId = await CreateCollectionAsync(factory.CreateAuthedClient(owner));

        // Act
        var response = await factory.CreateClient().GetAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static async Task<int> CreateCollectionAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("Favourites"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return IdFromLocation(response);
    }

    private static async Task<int> CreateQuoteAsync(HttpClient client, string text = "Hello")
    {
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", text));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return IdFromLocation(response);
    }

    private static int IdFromLocation(HttpResponseMessage response) =>
        int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
}
