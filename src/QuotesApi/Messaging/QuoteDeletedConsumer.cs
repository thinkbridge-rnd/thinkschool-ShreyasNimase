using Azure.Messaging.ServiceBus;
using QuotesApi.Extensions;

namespace QuotesApi.Messaging;

public sealed class QuoteDeletedConsumer(
    ServiceBusClient client, QuoteDeletedHandler handler, ILogger<QuoteDeletedConsumer> logger) : IHostedService
{
    private readonly List<ServiceBusProcessor> _processors = [];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Two processors on one subscription compete: each message goes to only one of them.
        Add(QuoteDeletedHandler.CleanupSubscription, args => handler.CleanupAsync(args, 1));
        Add(QuoteDeletedHandler.CleanupSubscription, args => handler.CleanupAsync(args, 2));
        Add(QuoteDeletedHandler.AuditSubscription, handler.AuditAsync);

        foreach (var processor in _processors)
            await processor.StartProcessingAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) =>
        Task.WhenAll(_processors.Select(p => p.StopProcessingAsync(cancellationToken)));

    private void Add(string subscription, Func<ProcessMessageEventArgs, Task> handle)
    {
        var processor = client.CreateProcessor(MessagingExtensions.Topic, subscription,
            new ServiceBusProcessorOptions { AutoCompleteMessages = false });
        processor.ProcessMessageAsync += handle;
        processor.ProcessErrorAsync += e =>
        {
            logger.LogError(e.Exception, "Service Bus error on {EntityPath} during {ErrorSource}",
                e.EntityPath, e.ErrorSource);
            return Task.CompletedTask;
        };
        _processors.Add(processor);
    }
}
