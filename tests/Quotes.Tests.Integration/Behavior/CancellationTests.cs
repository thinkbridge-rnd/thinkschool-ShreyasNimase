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

// Gate: signals "the request is inside the repository", then waits until the token is cancelled.
public sealed class BlockingCollectionRepository(ICollectionRepository inner, TaskCompletionSource started)
    : ICollectionRepository
{
    public async Task AddAsync(Collection collection, CancellationToken ct)
    {
        started.TrySetResult();
        await Task.Delay(Timeout.Infinite, ct);   // only cancellation gets us out
        await inner.AddAsync(collection, ct);     // never reached when cancelled
    }

    public Task<Collection?> GetByIdAsync(int id, CancellationToken ct) => inner.GetByIdAsync(id, ct);
    public Task UpdateAsync(Collection collection, CancellationToken ct) => inner.UpdateAsync(collection, ct);
    public Task DeleteAsync(Collection collection, CancellationToken ct) => inner.DeleteAsync(collection, ct);
}

// Records the final status code the server set, after every other middleware has run.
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
    private static readonly TimeSpan Timeout5s = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task CreateCollection_ClientCancels_Returns499AndNothingSaved()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var status = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        // TestAuth.CreateFactory sets the DB path AND the test signing key, so this test no
        // longer depends on local user-secrets (CI has none: ValidateOnStart would throw).
        await using var factory = TestAuth.CreateFactory(services =>
        {
            services.RemoveAll<ICollectionRepository>();
            services.AddScoped<ICollectionRepository>(sp => new BlockingCollectionRepository(
                new CollectionRepository(sp.GetRequiredService<QuoteDbContext>()), started));
            services.AddSingleton<IStartupFilter>(new StatusCaptureFilter(status));
        });

        // POST /api/collections now needs a token with quotes.write; without one we'd get a 401
        // before ever reaching the repository, and this test would hang on "started".
        var user = await TestAuth.AddUserAsync(factory.Services, "ada@test.local", "pw");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestAuth.MintToken(factory.Services, user));
        using var cts = new CancellationTokenSource();

        // Start the request but don't await it yet.
        var call = client.PostAsJsonAsync("/api/collections",
            new CreateCollectionRequest("Favourites"), cts.Token);

        // The request is now parked inside the repository.
        await started.Task.WaitAsync(Timeout5s);

        cts.Cancel();   // the "client disconnects"

        // Every await has a timeout, so a broken cancellation chain fails fast instead of hanging.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call.WaitAsync(Timeout5s));
        Assert.Equal(StatusCodes.Status499ClientClosedRequest, await status.Task.WaitAsync(Timeout5s));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        Assert.Equal(0, await db.Collections.CountAsync());
    }
}
