using Azure.Messaging.ServiceBus;

namespace QuotesApi.Messaging;

public sealed class ServiceBusQuoteDeletedPublisher(
    ServiceBusSender sender, ILogger<ServiceBusQuoteDeletedPublisher> logger) : IQuoteDeletedPublisher
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    public async Task PublishAsync(int quoteId, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_timeout);

        var message = new ServiceBusMessage(BinaryData.FromObjectAsJson(new QuoteDeleted(quoteId)))
        {
            MessageId = $"quote-deleted-{quoteId}",
            Subject = nameof(QuoteDeleted),
            ContentType = "application/json"
        };

        try
        {
            await sender.SendMessageAsync(message, limit.Token);
            logger.LogInformation("Published QuoteDeleted for quote {QuoteId}", quoteId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Publishing QuoteDeleted for quote {QuoteId} failed", quoteId);
        }
    }
}
