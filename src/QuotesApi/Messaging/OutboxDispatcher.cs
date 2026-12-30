using System.Text.Json;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Messaging;

public sealed class OutboxDispatcher(
    IOutboxStore store, IQuoteDeletedPublisher publisher, IClock clock, ILogger<OutboxDispatcher> logger)
{
    private const int _batchSize = 20;

    public async Task DispatchAsync(CancellationToken ct)
    {
        foreach (var message in await store.GetUnsentAsync(_batchSize, ct))
        {
            try
            {
                var deleted = JsonSerializer.Deserialize<QuoteDeleted>(message.Payload)
                    ?? throw new JsonException("The payload is empty.");
                await publisher.PublishAsync(deleted.QuoteId, ct);
                message.SentAtUtc = clock.UtcNow.UtcDateTime;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                message.Attempts++;
                message.LastError = ex.GetType().Name;
                logger.LogError(ex, "Publishing outbox message {MessageId} failed", message.MessageId);
            }

            // Saved per row, so a crash repeats at most the message being sent.
            await store.SaveAsync(ct);
        }
    }
}
