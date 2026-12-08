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
        var dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:Quotes", $"Data Source={dbPath};Pooling=False");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IClock>();
                    services.AddSingleton<IClock>(new FakeClock(fixedNow));
                });
            });

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        response.EnsureSuccessStatusCode();

        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        Assert.Equal(fixedNow.UtcDateTime, quote!.CreatedAtUtc);
    }
}