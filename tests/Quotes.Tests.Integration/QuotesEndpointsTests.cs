using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Auth;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
public abstract class QuotesEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string Password = "test-password";

    [Fact]
    public async Task GetQuotes_EmptyDatabase_Returns200WithEmptyList()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();   // anonymous: reading is public

        var response = await client.GetAsync("/api/quotes");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var quotes = await response.Content.ReadFromJsonAsync<List<QuoteResponse>>();
        quotes.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_AnyEndpoint_ReturnsCorrelationIdHeader()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/quotes");

        // Assert
        response.Headers.TryGetValues("X-Correlation-ID", out var values).Should().BeTrue();
        values!.Single().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetQuotes_InvalidPageAndSize_Returns400ValidationProblem()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/quotes?page=0&size=500");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(400);
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("page", out _).Should().BeTrue();
        errors.TryGetProperty("size", out _).Should().BeTrue();
    }

    [Fact]
    public async Task GetQuoteById_UnknownId_Returns404()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/quotes/999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateQuote_WithoutToken_Returns401()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateQuote_WithToken_Returns201WithLocationAndFakeClockTime()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        quote!.Author.Should().Be("Ada");
        quote.Text.Should().Be("Hello");
        response.Headers.Location!.OriginalString.Should().Be($"/api/quotes/{quote.Id}");

        // Proves the IClock override reached the endpoint: the time is the fake clock's, not DateTime.UtcNow.
        quote.CreatedAtUtc.Should().Be(factory.Clock.UtcNow.UtcDateTime);

        // And the quote is really in the database: GET returns it.
        var get = await client.GetFromJsonAsync<QuoteResponse>(response.Headers.Location);
        get.Should().BeEquivalentTo(quote);
    }

    [Fact]
    public async Task CreateQuote_EmptyAuthor_Returns400ProblemDetails()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        // Validation errors name the field they belong to (ValidationProblemDetails), like the page/size errors.
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(400);
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("author", out var authorErrors).Should().BeTrue();
        authorErrors[0].GetString().Should().Contain("Author");
    }

    [Fact]
    public async Task CreateQuote_EmptyText_Returns400ValidationProblemOnText()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", ""));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("text", out var textErrors).Should().BeTrue();
        textErrors[0].GetString().Should().Contain("Text");
    }

    [Fact]
    public async Task CreateQuote_ReadOnlyScope_Returns403()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user, Policies.ScopeRead);   // logged in, but no quotes.write

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteQuote_Owner_Returns204ThenGetReturns404()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", Password);
        var client = factory.CreateAuthedClient(user);
        var id = await CreateQuoteAsync(client);

        var delete = await client.DeleteAsync($"/api/quotes/{id}");
        var get = await client.GetAsync($"/api/quotes/{id}");

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);   // soft-deleted -> hidden by the query filter
    }

    [Fact]
    public async Task DeleteQuote_NotTheOwner_Returns403()
    {
        await using var factory = CreateFactory();
        var owner = await factory.CreateUserAsync("ada@test.local", Password);
        var other = await factory.CreateUserAsync("bob@test.local", Password);
        var id = await CreateQuoteAsync(factory.CreateAuthedClient(owner));

        var response = await factory.CreateAuthedClient(other).DeleteAsync($"/api/quotes/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // Creates a quote and returns its id from the Location header ("/api/quotes/{id}").
    private static async Task<int> CreateQuoteAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }
}
