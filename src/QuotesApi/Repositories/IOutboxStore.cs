using QuotesApi.Data;

namespace QuotesApi.Repositories;

public interface IOutboxStore
{
    Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}
