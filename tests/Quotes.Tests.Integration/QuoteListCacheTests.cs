using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Models;

namespace Quotes.Tests.Integration;

public abstract class QuoteListCacheTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string _email = "ada@test.local";
    private const string _password = "test-password";

    [Fact]
    public async Task GetQuotes_AfterCreate_ShowsTheNewQuote()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateAuthedClient(user);
        (await ListAsync(client)).Should().BeEmpty();

        // Act
        var created = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        created.EnsureSuccessStatusCode();

        // Assert
        (await ListAsync(client)).Should().ContainSingle(q => q.Text == "Hello");
    }

    [Fact]
    public async Task GetQuotes_AfterDelete_NoLongerShowsTheQuote()
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateAuthedClient(user);
        var created = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        var quote = await created.Content.ReadFromJsonAsync<QuoteResponse>();
        (await ListAsync(client)).Should().ContainSingle();

        // Act
        var deleted = await client.DeleteAsync($"/api/quotes/{quote!.Id}");
        deleted.EnsureSuccessStatusCode();

        // Assert
        (await ListAsync(client)).Should().BeEmpty();
    }

    // A change made straight in the database skips invalidation, so only an uncached read sees it.
    [Theory]
    [InlineData("?page=1", 0)]
    [InlineData("?page=10", 0)]
    [InlineData("?page=11", 1)]
    [InlineData("?search=Ada", 1)]
    public async Task GetQuotes_AfterDirectDatabaseChange_SeesItOnlyWhenNotCached(string query, int expectedTotal)
    {
        // Arrange
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync(_email, _password);
        var client = factory.CreateClient();
        (await TotalAsync(client, query)).Should().Be(0);

        // Act
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
            db.Quotes.Add(Quote.Create("Ada", "Hello", factory.Clock.UtcNow.UtcDateTime, user.Id).Quote!);
            await db.SaveChangesAsync();
        }

        // Assert
        (await TotalAsync(client, query)).Should().Be(expectedTotal);
    }

    private static async Task<List<QuoteResponse>> ListAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<QuoteResponse>>("/api/quotes") ?? [];

    private static async Task<int> TotalAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/quotes{query}");
        response.EnsureSuccessStatusCode();
        return int.Parse(response.Headers.GetValues("X-Total-Count").Single());
    }
}
