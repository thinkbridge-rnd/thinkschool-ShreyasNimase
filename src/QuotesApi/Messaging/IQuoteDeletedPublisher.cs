namespace QuotesApi.Messaging;

public interface IQuoteDeletedPublisher
{
    Task PublishAsync(int quoteId, CancellationToken ct);
}
