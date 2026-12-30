using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

namespace QuotesApi.Repositories;

public sealed class OutboxStore(QuoteDbContext db) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken ct) =>
        await db.OutboxMessages
            .Where(m => m.SentAtUtc == null)
            .OrderBy(m => m.Id)
            .Take(count)
            .ToListAsync(ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
