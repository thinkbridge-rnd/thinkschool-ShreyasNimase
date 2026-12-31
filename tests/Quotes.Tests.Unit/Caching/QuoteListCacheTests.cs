using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using QuotesApi.Caching;
using QuotesApi.Extensions;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace Quotes.Tests.Unit.Caching;

public class QuoteListCacheTests
{
    [Fact]
    public async Task GetPageAsync_ManyConcurrentCallsForOnePage_LoadsOnce()
    {
        // Arrange
        var load = new TaskCompletionSource<(IReadOnlyList<Quote> Items, int Total)>();
        var repo = Substitute.For<IQuoteRepository>();
        repo.GetPageAsync(null, 1, 10, Arg.Any<CancellationToken>()).Returns(load.Task);

        await using var services = new ServiceCollection()
            .AddMetrics()
            .AddScoped(_ => repo)
            .AddQuoteCaching(new ConfigurationBuilder().Build())
            .BuildServiceProvider();
        var cache = services.GetRequiredService<QuoteListCache>();

        // Act
        var calls = Enumerable.Range(0, 100).Select(_ => cache.GetPageAsync(1, 10).AsTask()).ToList();
        load.SetResult(([], 7));
        var pages = await Task.WhenAll(calls);

        // Assert
        pages.Should().OnlyContain(p => p.Total == 7);
        await repo.Received(1).GetPageAsync(null, 1, 10, Arg.Any<CancellationToken>());
    }
}
