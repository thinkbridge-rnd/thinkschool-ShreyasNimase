using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Time;

namespace QuotesApi.Repositories;

public sealed class ProcessedMessageStore(QuoteDbContext db, IClock clock) : IProcessedMessageStore
{
    public Task<bool> ExistsAsync(string subscription, string messageId, CancellationToken ct) =>
        db.ProcessedMessages.AnyAsync(m => m.Subscription == subscription && m.MessageId == messageId, ct);

    // Saves every pending change in this scope with the row, so both are committed or neither is.
    public async Task MarkProcessedAsync(string subscription, string messageId, CancellationToken ct)
    {
        db.ProcessedMessages.Add(new ProcessedMessage
        {
            Subscription = subscription,
            MessageId = messageId,
            ProcessedAtUtc = clock.UtcNow.UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }
}
