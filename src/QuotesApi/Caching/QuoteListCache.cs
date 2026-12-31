using System.Diagnostics.Metrics;
using Microsoft.Extensions.Caching.Hybrid;
using QuotesApi.Dtos;
using QuotesApi.Extensions;
using QuotesApi.Repositories;

namespace QuotesApi.Caching;

public sealed record QuotePage(List<QuoteResponse> Items, int Total);

public sealed class QuoteListCache(HybridCache cache, IServiceScopeFactory scopes, IMeterFactory meters)
{
    private const string _tag = "quotes";

    private readonly Counter<long> _requests =
        meters.Create(TelemetryExtensions.SourceName).CreateCounter<long>("quotes.list.requests");

    private readonly Counter<long> _loads =
        meters.Create(TelemetryExtensions.SourceName).CreateCounter<long>("quotes.list.loads");

    public ValueTask<QuotePage> GetPageAsync(int page, int size)
    {
        _requests.Add(1);

        return cache.GetOrCreateAsync(
            $"quotes:list:{page}:{size}",
            async token =>
            {
                _loads.Add(1);

                // Own scope: the load is shared, so it must not use one request's DbContext.
                await using var scope = scopes.CreateAsyncScope();
                var repo = scope.ServiceProvider.GetRequiredService<IQuoteRepository>();
                var (quotes, total) = await repo.GetPageAsync(null, page, size, token);
                return new QuotePage(quotes.Select(QuoteResponse.From).ToList(), total);
            },
            tags: [_tag],
            // None keeps the load on this request's context, so traces and the correlation ID survive.
            cancellationToken: CancellationToken.None);
    }

    public ValueTask InvalidateAsync(CancellationToken ct) => cache.RemoveByTagAsync(_tag, ct);
}
