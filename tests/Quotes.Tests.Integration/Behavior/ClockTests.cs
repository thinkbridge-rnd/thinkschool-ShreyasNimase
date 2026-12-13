using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Dtos;
using QuotesApi.Time;

namespace QuotesApi.Tests;

public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; } = now;
}

public class ClockTests
{
    [Fact]
    public async Task CreateQuote_StampsTimeFromClock()
    {
        var fixedNow = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

        await using var factory = TestAuth.CreateFactory(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(new FakeClock(fixedNow));
        });

        // POST is locked now, so log in first. The token is minted with the real clock:
        // a 2030 token would be "not valid yet" today.
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw-ada");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestAuth.MintToken(factory.Services, user));

        var response = await client.PostAsJsonAsync(
            "/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        response.EnsureSuccessStatusCode();

        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        Assert.Equal(fixedNow.UtcDateTime, quote!.CreatedAtUtc);
    }
}