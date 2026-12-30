using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuotesApi.Messaging;

namespace Quotes.Tests.Integration.Infrastructure;

public static class OutboxExtensions
{
    // The running relay could send a row before the test checks it.
    public static Task StopOutboxRelayAsync(this IServiceProvider services) =>
        services.GetServices<IHostedService>().OfType<OutboxRelay>().Single().StopAsync(CancellationToken.None);

    public static async Task DispatchOutboxOnceAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(CancellationToken.None);
    }
}
