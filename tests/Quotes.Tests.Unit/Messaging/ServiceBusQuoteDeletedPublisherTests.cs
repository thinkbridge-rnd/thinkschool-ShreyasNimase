using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using QuotesApi.Messaging;

namespace Quotes.Tests.Unit.Messaging;

public class ServiceBusQuoteDeletedPublisherTests
{
    [Fact]
    public async Task PublishAsync_DeletedQuote_SendsMessageWithStableIdAndBody()
    {
        // Arrange
        var sender = Substitute.For<ServiceBusSender>();
        var publisher = new ServiceBusQuoteDeletedPublisher(
            sender, NullLogger<ServiceBusQuoteDeletedPublisher>.Instance);

        ServiceBusMessage? sent = null;
        await sender.SendMessageAsync(Arg.Do<ServiceBusMessage>(m => sent = m), Arg.Any<CancellationToken>());

        // Act
        await publisher.PublishAsync(7, CancellationToken.None);

        // Assert
        sent.Should().NotBeNull();
        sent!.MessageId.Should().Be("quote-deleted-7"); // ! is safe: asserted not null above
        sent.Body.ToString().Should().Be("""{"QuoteId":7}""");
    }

    [Fact]
    public async Task PublishAsync_SendFails_Throws()
    {
        // Arrange
        var sender = Substitute.For<ServiceBusSender>();
        sender.SendMessageAsync(Arg.Any<ServiceBusMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ServiceBusException("down", ServiceBusFailureReason.ServiceCommunicationProblem));
        var publisher = new ServiceBusQuoteDeletedPublisher(
            sender, NullLogger<ServiceBusQuoteDeletedPublisher>.Instance);

        // Act
        var publish = () => publisher.PublishAsync(7, CancellationToken.None);

        // Assert
        await publish.Should().ThrowAsync<ServiceBusException>();
    }
}
