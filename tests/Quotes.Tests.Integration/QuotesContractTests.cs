using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

// Pins what frontend/quotes-web relies on: change these only together with the Angular client.
[Trait("Db", "Sqlite")]
public sealed class QuotesContractTests
{
    private const string _password = "test-password";

    private static readonly string[] _quoteFields = ["id", "author", "text", "createdAtUtc"];

    [Fact]
    public async Task GetQuotes_NoQuotes_ReturnsEmptyJsonArray()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/quotes?page=1&size=20");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("[]");
    }

    [Fact]
    public async Task GetAndPost_ExistingQuote_UseCamelCaseFieldsAndOnlyDetailHasOwner()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var created = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        using var createdJson = await ReadJsonAsync(created);
        using var pageJson = await ReadJsonAsync(await client.GetAsync("/api/quotes"));
        using var oneJson = await ReadJsonAsync(await client.GetAsync(created.Headers.Location));

        // Assert
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        FieldNames(createdJson.RootElement).Should().Equal(_quoteFields);
        FieldNames(pageJson.RootElement[0]).Should().Equal(_quoteFields);
        FieldNames(oneJson.RootElement).Should().Equal([.. _quoteFields, "ownerId"]);
        oneJson.RootElement.GetProperty("ownerId").GetGuid().Should().Be(user.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetQuoteById_MissingOrDeleted_Returns404ProblemDetails(bool deleted)
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var url = "/api/quotes/999";
        if (deleted)
        {
            var created = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
            url = created.Headers.Location!.OriginalString;
            (await client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        // Act
        var response = await client.GetAsync(url);

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    public async Task GetQuoteById_NonIntegerId_Returns404ProblemDetails(string id)
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.GetAsync($"/api/quotes/{id}");

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    public async Task DeleteQuote_NonIntegerId_Returns404ProblemDetails(string id)
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.DeleteAsync($"/api/quotes/{id}");

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("size=101", "size")]
    public async Task GetQuotes_InvalidPaging_Returns400KeyedByParameter(string query, string key)
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync($"/api/quotes?{query}");

        // Assert
        await AssertValidationProblemAsync(response, key);
    }

    [Fact]
    public async Task GetQuotes_SearchTooLong_Returns400KeyedBySearch()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync($"/api/quotes?search={new string('a', 101)}");

        // Assert
        await AssertValidationProblemAsync(response, "search");
    }

    [Fact]
    public async Task GetQuotes_AnyRequest_ReturnsTotalCountHeader()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Again"));

        // Act
        var response = await client.GetAsync("/api/quotes?page=1&size=1");

        // Assert
        response.Headers.TryGetValues("X-Total-Count", out var values).Should().BeTrue();
        values!.Single().Should().Be("2");
    }

    [Theory]
    [InlineData("", "Hello", "author")]
    [InlineData("Ada", "", "text")]
    public async Task PostQuote_BlankField_Returns400KeyedByField(string author, string text, string key)
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(author, text));

        // Assert
        await AssertValidationProblemAsync(response, key);
    }

    [Fact]
    public async Task PostQuote_NoToken_Returns401ProblemDetails()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        // Assert
        await AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static IEnumerable<string> FieldNames(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name);

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var json = await ReadJsonAsync(response);
        json.RootElement.GetProperty("status").GetInt32().Should().Be((int)status);
        json.RootElement.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
    }

    private static async Task AssertValidationProblemAsync(HttpResponseMessage response, string key)
    {
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);

        using var json = await ReadJsonAsync(response);
        var errors = json.RootElement.GetProperty("errors");
        FieldNames(errors).Should().Equal(key);
        errors.GetProperty(key)[0].GetString().Should().NotBeNullOrWhiteSpace();
    }
}
