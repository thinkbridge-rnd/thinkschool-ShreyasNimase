using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

public abstract class QuotesEndpointsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string _password = "test-password";

    [Fact]
    public async Task GetQuotes_EmptyDatabase_Returns200WithEmptyList()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/quotes");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var quotes = await response.Content.ReadFromJsonAsync<List<QuoteResponse>>();
        quotes.Should().BeEmpty();
    }

    [Fact]
    public async Task GetQuotes_SeveralQuotes_ReturnsNewestFirstAcrossPages()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var first = await CreateQuoteAsync(client);
        var second = await CreateQuoteAsync(client);
        var third = await CreateQuoteAsync(client);

        // Act
        var pageOne = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?page=1&size=2");
        var pageTwo = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?page=2&size=2");

        // Assert
        pageOne!.Select(q => q.Id).Should().Equal(third, second);
        pageTwo!.Select(q => q.Id).Should().Equal(first);
    }

    [Fact]
    public async Task GetMyQuotes_TwoUsers_ReturnsOnlyTheCallersNewestFirstAcrossPages()
    {
        // Arrange
        await using var factory = CreateFactory();
        var ada = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));
        var bob = factory.CreateAuthedClient(await factory.CreateUserAsync("bob@test.local", _password));
        var first = await CreateQuoteAsync(ada);
        await CreateQuoteAsync(bob);
        var second = await CreateQuoteAsync(ada);
        var third = await CreateQuoteAsync(ada);

        // Act
        var pageOne = await ada.GetAsync("/api/quotes/mine?page=1&size=2");
        var pageTwo = await ada.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes/mine?page=2&size=2");

        // Assert
        pageOne.StatusCode.Should().Be(HttpStatusCode.OK);
        pageOne.Headers.GetValues("X-Total-Count").Should().Equal("3");
        (await pageOne.Content.ReadFromJsonAsync<List<QuoteResponse>>())!.Select(q => q.Id).Should().Equal(third, second);
        pageTwo!.Select(q => q.Id).Should().Equal(first);
    }

    [Fact]
    public async Task GetMyQuotes_Search_MatchesOnlyTheCallersQuotes()
    {
        // Arrange
        await using var factory = CreateFactory();
        var ada = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));
        var bob = factory.CreateAuthedClient(await factory.CreateUserAsync("bob@test.local", _password));
        var byAuthor = await CreateQuoteAsync(ada, "Grace Hopper", "Ships");
        var byText = await CreateQuoteAsync(ada, "Ada", "Grace under pressure");
        await CreateQuoteAsync(ada, "Alan", "Machines");
        await CreateQuoteAsync(bob, "Grace Hopper", "Not Ada's");

        // Act
        var quotes = await ada.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes/mine?search=Grace");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(byText, byAuthor);
    }

    [Fact]
    public async Task GetMyQuotes_ReadOnlyScope_Returns200()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var readOnly = factory.CreateAuthedClient(user, Policies.ScopeRead);

        // Act
        var response = await readOnly.GetAsync("/api/quotes/mine");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetMyQuotes_WithoutToken_Returns401()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var response = await factory.CreateClient().GetAsync("/api/quotes/mine");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMyQuotes_BadPaging_Returns400()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateAuthedClient(await factory.CreateUserAsync("ada@test.local", _password));

        // Act
        var response = await client.GetAsync("/api/quotes/mine?page=0&size=101");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Equal("page", "size");
    }

    [Fact]
    public async Task GetQuotes_SearchMatchesAuthorOrText_ReturnsOnlyMatches()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var byAuthor = await CreateQuoteAsync(client, "Grace Hopper", "Ships");
        var byText = await CreateQuoteAsync(client, "Ada", "Grace under pressure");
        await CreateQuoteAsync(client, "Alan", "Machines");

        // Act
        var quotes = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?search=Grace");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(byText, byAuthor);
    }

    [Fact]
    public async Task GetQuotes_SearchDiffersInCase_StillMatches()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var match = await CreateQuoteAsync(client, "Ada Lovelace", "Numbers");
        await CreateQuoteAsync(client, "Alan", "Machines");

        // Act
        var quotes = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?search=LOVELACE");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(match);
    }

    [Fact]
    public async Task GetQuotes_SearchMatchBeyondFirstPage_IsFound()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var oldest = await CreateQuoteAsync(client, "Ada", "Needle");
        await CreateQuoteAsync(client);
        await CreateQuoteAsync(client);

        // Act
        var quotes = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?search=Needle&page=1&size=2");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(oldest);
    }

    [Fact]
    public async Task GetQuotes_SearchWithPaging_ReturnsNewestFirstAndTotalCount()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var first = await CreateQuoteAsync(client, "Ada", "Needle one");
        var second = await CreateQuoteAsync(client, "Ada", "Needle two");
        await CreateQuoteAsync(client);
        var third = await CreateQuoteAsync(client, "Ada", "Needle three");

        // Act
        var pageOne = await client.GetAsync("/api/quotes?search=Needle&page=1&size=2");
        var pageTwo = await client.GetAsync("/api/quotes?search=Needle&page=2&size=2");

        // Assert
        var pageOneQuotes = await pageOne.Content.ReadFromJsonAsync<List<QuoteResponse>>();
        var pageTwoQuotes = await pageTwo.Content.ReadFromJsonAsync<List<QuoteResponse>>();
        pageOneQuotes!.Select(q => q.Id).Should().Equal(third, second);
        pageTwoQuotes!.Select(q => q.Id).Should().Equal(first);
        TotalCount(pageOne).Should().Be("3");
        TotalCount(pageTwo).Should().Be("3");
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("[")]
    [InlineData("\\")]
    public async Task GetQuotes_SearchWithWildcardCharacters_MatchesLiterally(string character)
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var match = await CreateQuoteAsync(client, "Ada", $"a{character}b");
        await CreateQuoteAsync(client, "Ada", "axb");

        // Act
        var quotes = await client.GetFromJsonAsync<List<QuoteResponse>>(
            $"/api/quotes?search={Uri.EscapeDataString(character)}");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(match);
    }

    [Fact]
    public async Task GetQuotes_SearchMatchesDeletedQuote_LeavesItOut()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var kept = await CreateQuoteAsync(client, "Ada", "Needle kept");
        var deleted = await CreateQuoteAsync(client, "Ada", "Needle deleted");
        await CreateQuoteAsync(client);
        (await client.DeleteAsync($"/api/quotes/{deleted}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await client.GetAsync("/api/quotes?search=Needle");

        // Assert
        var quotes = await response.Content.ReadFromJsonAsync<List<QuoteResponse>>();
        quotes!.Select(q => q.Id).Should().Equal(kept);
        TotalCount(response).Should().Be("1");
    }

    [Fact]
    public async Task GetQuotes_BlankSearch_ReturnsAll()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var first = await CreateQuoteAsync(client);
        var second = await CreateQuoteAsync(client);

        // Act
        var quotes = await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes?search=%20%20");

        // Assert
        quotes!.Select(q => q.Id).Should().Equal(second, first);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        quote!.Author.Should().Be("Ada");
        quote.Text.Should().Be("Hello");
        response.Headers.Location!.OriginalString.Should().Be($"/api/quotes/{quote.Id}");

        quote.CreatedAtUtc.Should().Be(factory.Clock.UtcNow.UtcDateTime);

        var get = await client.GetFromJsonAsync<QuoteResponse>(response.Headers.Location);
        get.Should().BeEquivalentTo(quote);
    }

    [Fact]
    public async Task CreateQuote_EmptyAuthor_Returns400ProblemDetails()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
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
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user, Policies.ScopeRead);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteQuote_Owner_Returns204ThenGetReturns404()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var id = await CreateQuoteAsync(client);

        var delete = await client.DeleteAsync($"/api/quotes/{id}");
        var get = await client.GetAsync($"/api/quotes/{id}");

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);   // soft-deleted -> hidden by the query filter
    }

    [Fact]
    public async Task DeleteQuote_Succeeds_WritesUnsentOutboxRow()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", _password);
        var client = factory.CreateAuthedClient(user);
        var id = await CreateQuoteAsync(client);
        await factory.Services.StopOutboxRelayAsync();

        // Act
        var response = await client.DeleteAsync($"/api/quotes/{id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var rows = await db.OutboxMessages.AsNoTracking().ToListAsync();
        var row = rows.Should().ContainSingle().Subject;
        row.MessageId.Should().Be($"quote-deleted-{id}");
        row.Type.Should().Be("QuoteDeleted");
        row.Payload.Should().Be($$"""{"QuoteId":{{id}}}""");
        row.CreatedAtUtc.Should().Be(factory.Clock.UtcNow.UtcDateTime);
        row.SentAtUtc.Should().BeNull();
        row.Attempts.Should().Be(0);
    }

    [Fact]
    public async Task DeleteQuote_NotTheOwner_Returns403()
    {
        await using var factory = CreateFactory();
        var owner = await factory.CreateUserAsync("ada@test.local", _password);
        var other = await factory.CreateUserAsync("bob@test.local", _password);
        var id = await CreateQuoteAsync(factory.CreateAuthedClient(owner));

        var response = await factory.CreateAuthedClient(other).DeleteAsync($"/api/quotes/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static string? TotalCount(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-Total-Count", out var values) ? values.Single() : null;

    private static async Task<int> CreateQuoteAsync(HttpClient client, string author = "Ada", string text = "Hello")
    {
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(author, text));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
    }
}
