using Azure.Identity;
using Azure.Messaging.ServiceBus;
using QuotesApi.BackgroundJobs;
using QuotesApi.Messaging;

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
            return services;
        }

        services.AddSingleton(_ => new ServiceBusClient(serviceBusNamespace, new DefaultAzureCredential()));
        services.AddSingleton(sp => sp.GetRequiredService<ServiceBusClient>().CreateSender(Topic));
        services.AddSingleton<IQuoteDeletedPublisher, ServiceBusQuoteDeletedPublisher>();
        services.AddSingleton<QuoteDeletedHandler>();
        services.AddHostedService<QuoteDeletedConsumer>();
        return services;
    }
}
