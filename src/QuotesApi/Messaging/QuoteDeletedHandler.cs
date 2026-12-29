using System.Text.Json;
using Azure.Messaging.ServiceBus;
using QuotesApi.Repositories;

namespace QuotesApi.Messaging;

public sealed class QuoteDeletedHandler(IServiceScopeFactory scopeFactory, ILogger<QuoteDeletedHandler> logger)
{
    // Below the 30 second shutdown timeout of the .NET host and Container Apps.
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

    public Task CleanupAsync(ProcessMessageEventArgs args, int worker) =>
        HandleAsync(args, async (quoteId, ct) =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ICollectionRepository>();
            var count = await repository.RemoveQuoteAsync(quoteId, ct);
            logger.LogInformation("Worker {Worker} removed quote {QuoteId} from {Count} collections",
                worker, quoteId, count);
        });

    public Task AuditAsync(ProcessMessageEventArgs args) =>
        HandleAsync(args, (quoteId, _) =>
        {
            logger.LogInformation("Audit: quote {QuoteId} was deleted (message {MessageId})",
                quoteId, args.Message.MessageId);
            return Task.CompletedTask;
        });

    private async Task HandleAsync(ProcessMessageEventArgs args, Func<int, CancellationToken, Task> work)
    {
        var message = args.Message;
        if (ReadQuoteId(message) is not { } quoteId)
        {
            await args.DeadLetterMessageAsync(
                message, "UnreadableBody", "The body is not a QuoteDeleted event.", CancellationToken.None);
            logger.LogWarning("Dead-lettered unreadable message {MessageId}", message.MessageId);
            return;
        }

        // Not args.CancellationToken: it is cancelled when the processor stops, so running work could not finish.
        using var limit = new CancellationTokenSource(_timeout);
        try
        {
            await work(quoteId, limit.Token);
            await args.CompleteMessageAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Handling message {MessageId} failed on delivery {DeliveryCount}",
                message.MessageId, message.DeliveryCount);
            await args.AbandonMessageAsync(message, cancellationToken: CancellationToken.None);
        }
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
