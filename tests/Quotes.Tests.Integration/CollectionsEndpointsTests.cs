using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Auth;
using QuotesApi.BackgroundJobs;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Endpoints;

namespace Quotes.Tests.Integration;

public abstract class CollectionsEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string _password = "test-password";

    [Fact]
    public async Task AddItem_ExistingAndMissingQuote_Returns200Then404()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var owner = await factory.CreateUserAsync("ada@test.local", _password);
        var other = await factory.CreateUserAsync("bob@test.local", _password);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var owner = await factory.CreateUserAsync("ada@test.local", _password);
        var other = await factory.CreateUserAsync("bob@test.local", _password);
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
        var owner = await factory.CreateUserAsync("ada@test.local", _password);
        var collectionId = await CreateCollectionAsync(factory.CreateAuthedClient(owner));

        // Act
        var response = await factory.CreateClient().GetAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListCollections_TwoUsers_ReturnsOnlyTheCallersCollections()
    {
        // Arrange
        await using var factory = CreateFactory();
        var ada = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));
        var bob = factory.CreateAuthedClient(await factory.CreateUserAsync("bob@test.local", _password));
        var quoteId = await CreateQuoteAsync(ada);
        await CreateCollectionWithQuoteAsync(ada, "First", quoteId);
        await CreateCollectionWithQuoteAsync(bob, "Not Ada's", quoteId);
        var emptyId = await CreateCollectionAsync(ada);

        // Act
        var response = await ada.GetAsync("/api/collections");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<List<CollectionSummaryResponse>>() ?? [];
        body.Select(c => c.Name).Should().Equal("First", "Favourites");
        body[0].QuoteIds.Should().Equal(quoteId);
        body[1].Id.Should().Be(emptyId);
        body[1].QuoteIds.Should().BeEmpty();
    }

    [Fact]
    public async Task ListCollections_NoCollections_ReturnsEmptyList()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));

        // Act
        var response = await client.GetAsync("/api/collections");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<CollectionSummaryResponse>>()).Should().BeEmpty();
    }

    [Fact]
    public async Task ListCollections_ReadOnlyScope_Returns200()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var readOnly = factory.CreateAuthedClient(user, Policies.ScopeRead);

        // Act
        var response = await readOnly.GetAsync("/api/collections");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ListCollections_WithoutToken_Returns401()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var response = await factory.CreateClient().GetAsync("/api/collections");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static async Task<int> CreateCollectionAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("Favourites"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return IdFromLocation(response);
    }

    [Fact]
    public async Task DeleteCollection_Owner_Returns204AndKeepsItsQuotesAndOtherCollections()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));
        var quoteId = await CreateQuoteAsync(client);
        await CreateCollectionWithQuoteAsync(client, "Keep", quoteId);
        var collectionId = await CreateCollectionAsync(client);
        var add = await client.PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(quoteId));
        add.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var response = await client.DeleteAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/collections/{collectionId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync($"/api/quotes/{quoteId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var left = await client.GetFromJsonAsync<List<CollectionSummaryResponse>>("/api/collections");
        left!.Should().ContainSingle().Which.QuoteIds.Should().Equal(quoteId);
    }

    [Fact]
    public async Task DeleteCollection_NotTheOwner_Returns403AndKeepsIt()
    {
        // Arrange
        await using var factory = CreateFactory();
        var owner = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));
        var other = factory.CreateAuthedClient(await factory.CreateUserAsync("bob@test.local", _password));
        var collectionId = await CreateCollectionAsync(owner);

        // Act
        var response = await other.DeleteAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await owner.GetAsync($"/api/collections/{collectionId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteCollection_ReadOnlyScope_Returns403()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var collectionId = await CreateCollectionAsync(factory.CreateAuthedClient(user));

        // Act
        var response = await factory.CreateAuthedClient(user, Policies.ScopeRead)
            .DeleteAsync($"/api/collections/{collectionId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteCollection_Missing_Returns404()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));

        // Act
        var response = await client.DeleteAsync("/api/collections/999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteCollection_WithoutToken_Returns401()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var response = await factory.CreateClient().DeleteAsync("/api/collections/1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Delete_QuoteInTwoCollections_RemovesItFromBoth()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var quoteId = await CreateQuoteAsync(client);
        await CreateCollectionWithQuoteAsync(client, "First", quoteId);
        await CreateCollectionWithQuoteAsync(client, "Second", quoteId);
        await factory.Services.StopOutboxRelayAsync();

        // Act
        var response = await client.DeleteAsync($"/api/quotes/{quoteId}");
        await factory.Services.DispatchOutboxOnceAsync();
        await DrainCleanupQueueAsync(factory);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CountCollectionsHoldingAsync(factory, quoteId)).Should().Be(0);
    }

    [Fact]
    public async Task Delete_QuoteInNoCollection_LeavesWorkerRunning()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var unused = await CreateQuoteAsync(client, "Unused");
        var used = await CreateQuoteAsync(client, "Used");
        await CreateCollectionWithQuoteAsync(client, "Favourites", used);
        await factory.Services.StopOutboxRelayAsync();

        // Act
        var first = await client.DeleteAsync($"/api/quotes/{unused}");
        var second = await client.DeleteAsync($"/api/quotes/{used}");
        await factory.Services.DispatchOutboxOnceAsync();
        await DrainCleanupQueueAsync(factory);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CountCollectionsHoldingAsync(factory, used)).Should().Be(0);
    }

    private static async Task CreateCollectionWithQuoteAsync(HttpClient client, string name, int quoteId)
    {
        var create = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest(name));
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var add = await client.PostAsJsonAsync(
            $"/api/collections/{IdFromLocation(create)}/items", new AddItemRequest(quoteId));
        add.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // Stopping the worker drains the queue, so there is nothing to poll for.
    private static Task DrainCleanupQueueAsync(QuotesApiFactory factory) =>
        factory.Services.GetServices<IHostedService>().OfType<QuoteCleanupService>().Single()
            .StopAsync(CancellationToken.None);

    private static async Task<int> CountCollectionsHoldingAsync(QuotesApiFactory factory, int quoteId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var collections = await db.Collections.AsNoTracking().ToListAsync();
        return collections.Count(c => c.Items.Any(i => i.QuoteId == quoteId));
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
