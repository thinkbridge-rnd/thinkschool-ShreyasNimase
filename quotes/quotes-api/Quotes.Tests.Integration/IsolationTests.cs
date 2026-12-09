using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Data;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration;

// Two identical tests: each adds ONE quote and expects exactly ONE in the database.
// If the database were shared, whichever ran second would see 2 and fail.
// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
public abstract class IsolationTests
{
    protected abstract QuotesApiFactory CreateFactory();

    [Fact]
    public async Task CreateQuote_FirstTest_SeesOnlyItsOwnRow() => await CreateOneQuoteAndCountAsync();

    [Fact]
    public async Task CreateQuote_SecondTest_SeesOnlyItsOwnRow() => await CreateOneQuoteAndCountAsync();

    private async Task CreateOneQuoteAndCountAsync()
    {
        await using var factory = CreateFactory();
        var user = await factory.CreateUserAsync("ada@test.local", "test-password");
        var client = factory.CreateAuthedClient(user);

        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        (await db.Quotes.CountAsync()).Should().Be(1);
    }
}
