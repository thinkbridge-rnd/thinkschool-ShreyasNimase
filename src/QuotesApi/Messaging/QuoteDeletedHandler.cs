using System.Text.Json;
using Azure.Messaging.ServiceBus;
using QuotesApi.Repositories;

namespace QuotesApi.Messaging;

public sealed class QuoteDeletedHandler(IServiceScopeFactory scopeFactory, ILogger<QuoteDeletedHandler> logger)
{
    public const string CleanupSubscription = "cleanup";
    public const string AuditSubscription = "audit";

    // Below the 30 second shutdown timeout of the .NET host and Container Apps.
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    public Task CleanupAsync(ProcessMessageEventArgs args, int worker) =>
        HandleAsync(args, CleanupSubscription, async (quoteId, services, ct) =>
        {
            var repository = services.GetRequiredService<ICollectionRepository>();
            var collections = await repository.GetContainingQuoteAsync(quoteId, ct);

            // Not saved here: MarkProcessedAsync commits the removals together with the message id.
            foreach (var collection in collections)
                collection.RemoveItem(quoteId);

            return () => logger.LogInformation("Worker {Worker} removed quote {QuoteId} from {Count} collections",
                worker, quoteId, collections.Count);
        });

    public Task AuditAsync(ProcessMessageEventArgs args) =>
        HandleAsync(args, AuditSubscription, (quoteId, _, _) =>
        {
            logger.LogInformation("Audit: quote {QuoteId} was deleted (message {MessageId})",
                quoteId, args.Message.MessageId);
            return Task.FromResult<Action>(() => { });
        });

    // The work returns what to log once its changes are saved.
    private async Task HandleAsync(ProcessMessageEventArgs args, string subscription,
        Func<int, IServiceProvider, CancellationToken, Task<Action>> work)
    {
        var message = args.Message;
        if (string.IsNullOrWhiteSpace(message.MessageId))
        {
            await DeadLetterAsync(args, "MissingMessageId", "Without an id a repeat cannot be detected.");
            return;
        }

        if (ReadQuoteId(message) is not { } quoteId)
        {
            await DeadLetterAsync(args, "UnreadableBody", "The body is not a QuoteDeleted event.");
            return;
        }

        // Not args.CancellationToken: it is cancelled when the processor stops, so running work could not finish.
        using var limit = new CancellationTokenSource(_timeout);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<IProcessedMessageStore>();

            if (await store.ExistsAsync(subscription, message.MessageId, limit.Token))
            {
                logger.LogInformation("Skipping repeat of message {MessageId} on {Subscription}",
                    message.MessageId, subscription);
            }
            else
            {
                var logDone = await work(quoteId, scope.ServiceProvider, limit.Token);
                await store.MarkProcessedAsync(subscription, message.MessageId, limit.Token);
                logDone();
            }

            await args.CompleteMessageAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Handling message {MessageId} failed on delivery {DeliveryCount}",
                message.MessageId, message.DeliveryCount);
            await args.AbandonMessageAsync(message, cancellationToken: CancellationToken.None);
        }
    }

    private async Task DeadLetterAsync(ProcessMessageEventArgs args, string reason, string description)
    {
        await args.DeadLetterMessageAsync(args.Message, reason, description, CancellationToken.None);
        logger.LogWarning("Dead-lettered message {MessageId}: {Reason}", args.Message.MessageId, reason);
    }

    private static int? ReadQuoteId(ServiceBusReceivedMessage message)
    {
        try
        {
            var deleted = message.Body.ToObjectFromJson<QuoteDeleted>();
            return deleted is { QuoteId: > 0 } ? deleted.QuoteId : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
