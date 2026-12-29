using QuotesApi.BackgroundJobs;

namespace QuotesApi.Messaging;

public sealed class InMemoryQuoteDeletedPublisher(
    IQuoteCleanupQueue queue, ILogger<InMemoryQuoteDeletedPublisher> logger) : IQuoteDeletedPublisher
{
    public Task PublishAsync(int quoteId, CancellationToken ct)
    {
        if (!queue.TryEnqueue(quoteId))
            logger.LogWarning("Could not queue cleanup of quote {QuoteId}", quoteId);

        return Task.CompletedTask;
    }
}
