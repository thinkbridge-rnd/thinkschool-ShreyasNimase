namespace QuotesApi.Data;

public sealed class ProcessedMessage
{
    // Service Bus limits: 50 characters for a subscription name, 128 for a message id.
    public const int MaxSubscriptionLength = 50;
    public const int MaxMessageIdLength = 128;

    public required string Subscription { get; init; }
    public required string MessageId { get; init; }
    public required DateTime ProcessedAtUtc { get; init; }
}
