using QuotesApi.BackgroundJobs;

namespace QuotesApi.Messaging;

public sealed class InMemoryQuoteDeletedPublisher(IQuoteCleanupQueue queue) : IQuoteDeletedPublisher
{
    public Task PublishAsync(int quoteId, CancellationToken ct)
    {
        if (!queue.TryEnqueue(quoteId))
            throw new InvalidOperationException("The quote cleanup queue is full or closed.");

        return Task.CompletedTask;
    }
}
