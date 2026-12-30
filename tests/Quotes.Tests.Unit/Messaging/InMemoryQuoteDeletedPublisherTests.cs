using NSubstitute;
using QuotesApi.BackgroundJobs;
using QuotesApi.Messaging;

namespace Quotes.Tests.Unit.Messaging;

public class InMemoryQuoteDeletedPublisherTests
{
    [Fact]
    public async Task PublishAsync_QueueFull_Throws()
    {
        // Arrange
        var queue = Substitute.For<IQuoteCleanupQueue>();
        queue.TryEnqueue(7).Returns(false);
        var publisher = new InMemoryQuoteDeletedPublisher(queue);

        // Act
        var publish = () => publisher.PublishAsync(7, CancellationToken.None);

        // Assert
        await publish.Should().ThrowAsync<InvalidOperationException>();
    }
}
