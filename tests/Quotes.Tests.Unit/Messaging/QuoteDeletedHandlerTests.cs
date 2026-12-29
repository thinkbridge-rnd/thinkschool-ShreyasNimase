using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using QuotesApi.Messaging;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace Quotes.Tests.Unit.Messaging;

public class QuoteDeletedHandlerTests
{
    private readonly IProcessedMessageStore _store = Substitute.For<IProcessedMessageStore>();

    [Fact]
    public async Task CleanupAsync_QuoteInCollection_RemovesItAndCompletes()
    {
        // Arrange
        var collection = new Collection("Favourites", Guid.NewGuid());
        collection.AddItem(7, DateTimeOffset.UnixEpoch);
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(7, Arg.Any<CancellationToken>()).Returns([collection]);
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message("""{"QuoteId":7}""", receiver);
        var handler = CreateHandler(repository);

        // Act
        await handler.CleanupAsync(args, 1);

        // Assert
        collection.Items.Should().BeEmpty();
        await _store.Received(1).MarkProcessedAsync("cleanup", "quote-deleted-7", Arg.Any<CancellationToken>());
        await receiver.Received(1).CompleteMessageAsync(args.Message, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task CleanupAsync_UnreadableBody_DeadLetters(string body)
    {
        // Arrange
        var repository = Substitute.For<ICollectionRepository>();
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message(body, receiver);
        var handler = CreateHandler(repository);

        // Act
        await handler.CleanupAsync(args, 1);

        // Assert
        await receiver.Received(1).DeadLetterMessageAsync(
            args.Message, "UnreadableBody", Arg.Any<string>(), Arg.Any<CancellationToken>());
        await receiver.DidNotReceive().CompleteMessageAsync(args.Message, Arg.Any<CancellationToken>());
        repository.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task CleanupAsync_RepositoryThrows_Abandons()
    {
        // Arrange
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(7, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("boom"));
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message("""{"QuoteId":7}""", receiver);
        var handler = CreateHandler(repository);

        // Act
        await handler.CleanupAsync(args, 1);

        // Assert
        await receiver.Received(1).AbandonMessageAsync(
            args.Message, Arg.Any<IDictionary<string, object>>(), Arg.Any<CancellationToken>());
        await receiver.DidNotReceive().CompleteMessageAsync(args.Message, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuditAsync_ValidMessage_Completes()
    {
        // Arrange
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message("""{"QuoteId":7}""", receiver);
        var handler = CreateHandler(Substitute.For<ICollectionRepository>());

        // Act
        await handler.AuditAsync(args);

        // Assert
        await receiver.Received(1).CompleteMessageAsync(args.Message, Arg.Any<CancellationToken>());
    }

    private static ProcessMessageEventArgs Message(string body, ServiceBusReceiver receiver) =>
        new(ServiceBusModelFactory.ServiceBusReceivedMessage(
                body: BinaryData.FromString(body), messageId: "quote-deleted-7", deliveryCount: 1),
            receiver, CancellationToken.None);

    private QuoteDeletedHandler CreateHandler(ICollectionRepository repository)
    {
        var services = new ServiceCollection()
            .AddScoped(_ => repository)
            .AddScoped(_ => _store)
            .BuildServiceProvider();
        return new QuoteDeletedHandler(services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<QuoteDeletedHandler>.Instance);
    }
}
