namespace QuotesApi.Repositories;

public interface IProcessedMessageStore
{
    Task<bool> ExistsAsync(string subscription, string messageId, CancellationToken ct);
    Task MarkProcessedAsync(string subscription, string messageId, CancellationToken ct);
}
