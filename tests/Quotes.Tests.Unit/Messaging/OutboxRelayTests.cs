using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuotesApi.Data;
using QuotesApi.Messaging;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace Quotes.Tests.Unit.Messaging;

public class OutboxRelayTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task StartAsync_UnsentRow_PublishesIt()
    {
        // Arrange
        var row = new OutboxMessage
        {
            MessageId = "quote-deleted-7",
            Type = "QuoteDeleted",
            Payload = """{"QuoteId":7}""",
            CreatedAtUtc = DateTime.UnixEpoch
        };
        var saved = new TaskCompletionSource();
        var store = Substitute.For<IOutboxStore>();
        store.GetUnsentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([row]);
        store.SaveAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            saved.TrySetResult();
            return Task.CompletedTask;
        });
        var publisher = Substitute.For<IQuoteDeletedPublisher>();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(store)
            .AddSingleton(publisher)
            .AddSingleton<IClock>(new FakeClock(DateTimeOffset.UnixEpoch))
            .AddScoped<OutboxDispatcher>()
            .BuildServiceProvider();
        using var relay = new OutboxRelay(
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<OutboxRelay>.Instance);

        // Act
        await relay.StartAsync(CancellationToken.None);
        await saved.Task.WaitAsync(_timeout);
        await relay.StopAsync(CancellationToken.None);

        // Assert
        await publisher.Received().PublishAsync(7, Arg.Any<CancellationToken>());
        row.SentAtUtc.Should().Be(DateTime.UnixEpoch);
    }
}
