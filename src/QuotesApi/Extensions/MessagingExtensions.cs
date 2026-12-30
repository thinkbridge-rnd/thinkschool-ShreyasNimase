using Azure.Identity;
using Azure.Messaging.ServiceBus;
using QuotesApi.BackgroundJobs;
using QuotesApi.Messaging;
using QuotesApi.Repositories;

namespace QuotesApi.Extensions;

public static class MessagingExtensions
{
    public const string Topic = "quote-events";

    public static IServiceCollection AddQuoteDeletedMessaging(
        this IServiceCollection services, IConfiguration configuration)
    {
        var serviceBusNamespace = configuration["ServiceBus:Namespace"];

        if (string.IsNullOrWhiteSpace(serviceBusNamespace))
        {
            services.AddSingleton<IQuoteCleanupQueue, QuoteCleanupQueue>();
            services.AddHostedService<QuoteCleanupService>();
            services.AddSingleton<IQuoteDeletedPublisher, InMemoryQuoteDeletedPublisher>();
            return services.AddOutboxRelay();
        }

        services.AddSingleton(_ => new ServiceBusClient(serviceBusNamespace, new DefaultAzureCredential()));
        services.AddSingleton(sp => sp.GetRequiredService<ServiceBusClient>().CreateSender(Topic));
        services.AddSingleton<IQuoteDeletedPublisher, ServiceBusQuoteDeletedPublisher>();
        services.AddSingleton<QuoteDeletedHandler>();
        services.AddHostedService<QuoteDeletedConsumer>();
        return services.AddOutboxRelay();
    }

    // Called last: hosted services stop in reverse order, so the relay stops before the queue closes.
    private static IServiceCollection AddOutboxRelay(this IServiceCollection services)
    {
        services.AddScoped<IOutboxStore, OutboxStore>();
        services.AddScoped<OutboxDispatcher>();
        services.AddHostedService<OutboxRelay>();
        return services;
    }
}
