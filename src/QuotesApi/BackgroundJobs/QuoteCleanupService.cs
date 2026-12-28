using Microsoft.EntityFrameworkCore;
using QuotesApi.Repositories;

namespace QuotesApi.BackgroundJobs;

public sealed class QuoteCleanupService(
    IQuoteCleanupQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<QuoteCleanupService> logger,
    TimeSpan? drainLimit = null) : BackgroundService
{
    private const int _maxAttempts = 3;

    // Below the 30 second shutdown timeout of the .NET host and Container Apps.
    private readonly TimeSpan _drainLimit = drainLimit ?? TimeSpan.FromSeconds(20);
    // Never disposed: StopAsync can run after Dispose, and CancelAfter would then throw.
    private readonly CancellationTokenSource _jobs = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Not stoppingToken: it is cancelled when shutdown starts, so nothing would drain.
            await foreach (var quoteId in queue.ReadAllAsync(_jobs.Token))
            {
                await ProcessAsync(quoteId, _jobs.Token);
            }
        }
        catch (Exception) when (_jobs.IsCancellationRequested)
        {
            logger.LogWarning("Shutdown limit reached with {Waiting} quote cleanups waiting", queue.Count);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        queue.Complete();
        _jobs.CancelAfter(_drainLimit);
        await base.StopAsync(cancellationToken);
    }

    private async Task ProcessAsync(int quoteId, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await RemoveFromCollectionsAsync(quoteId, ct);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < _maxAttempts)
            {
                logger.LogInformation("Retrying cleanup of quote {QuoteId}", quoteId);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Cleanup of quote {QuoteId} failed", quoteId);
                return;
            }
        }
    }

    private async Task RemoveFromCollectionsAsync(int quoteId, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICollectionRepository>();
        var collections = await repository.GetContainingQuoteAsync(quoteId, ct);

        foreach (var collection in collections)
        {
            collection.RemoveItem(quoteId);
            await repository.UpdateAsync(collection, ct);
        }

        logger.LogInformation("Removed quote {QuoteId} from {Count} collections", quoteId, collections.Count);
    }
}
