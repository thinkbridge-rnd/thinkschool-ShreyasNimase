using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Data;
using QuotesApi.Endpoints;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace Quotes.Tests.Integration.Behavior;

public sealed class BlockingCollectionRepository(ICollectionRepository inner, TaskCompletionSource started)
    : ICollectionRepository
{
    public async Task AddAsync(Collection collection, CancellationToken ct)
    {
        started.TrySetResult();
        await Task.Delay(Timeout.Infinite, ct);   // only cancellation gets us out
        await inner.AddAsync(collection, ct);
    }

    public Task<Collection?> GetByIdAsync(int id, CancellationToken ct) => inner.GetByIdAsync(id, ct);
    public Task<IReadOnlyList<Collection>> GetByOwnerAsync(Guid ownerId, CancellationToken ct) =>
        inner.GetByOwnerAsync(ownerId, ct);
    public Task<IReadOnlyList<Collection>> GetContainingQuoteAsync(int quoteId, CancellationToken ct) =>
        inner.GetContainingQuoteAsync(quoteId, ct);
    public Task UpdateAsync(Collection collection, CancellationToken ct) => inner.UpdateAsync(collection, ct);
    public Task DeleteAsync(Collection collection, CancellationToken ct) => inner.DeleteAsync(collection, ct);
}

public sealed class StatusCaptureFilter(TaskCompletionSource<int> status) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (ctx, nxt) =>
        {
            try { await nxt(ctx); }
            finally { status.TrySetResult(ctx.Response.StatusCode); }
        });
        next(app);
    };
}

public class CancellationTests
{
    private static readonly TimeSpan _timeout5s = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task CreateCollection_ClientCancels_Returns499AndNothingSaved()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var status = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        // TestAuth.CreateFactory sets the signing key, so CI (no user-secrets) doesn't fail ValidateOnStart.
        await using var factory = TestAuth.CreateFactory(services =>
        {
            services.RemoveAll<ICollectionRepository>();
            services.AddScoped<ICollectionRepository>(sp => new BlockingCollectionRepository(
                new CollectionRepository(sp.GetRequiredService<QuoteDbContext>()), started));
            services.AddSingleton<IStartupFilter>(new StatusCaptureFilter(status));
        });

        // Without a token the request 401s before reaching the repository and the test would hang.
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestAuth.MintToken(factory.Services, user));
        using var cts = new CancellationTokenSource();

        var call = client.PostAsJsonAsync("/api/collections",
            new CreateCollectionRequest("Favourites"), cts.Token);

        await started.Task.WaitAsync(_timeout5s);

        cts.Cancel();

        // Timeouts so a broken cancellation chain fails fast instead of hanging.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call.WaitAsync(_timeout5s));
        Assert.Equal(StatusCodes.Status499ClientClosedRequest, await status.Task.WaitAsync(_timeout5s));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        Assert.Equal(0, await db.Collections.CountAsync());
    }
}
