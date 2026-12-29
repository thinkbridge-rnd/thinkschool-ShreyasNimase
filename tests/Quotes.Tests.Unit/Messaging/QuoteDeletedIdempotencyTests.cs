using Azure.Messaging.ServiceBus;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuotesApi.Data;
using QuotesApi.Messaging;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace Quotes.Tests.Unit.Messaging;

public class QuoteDeletedIdempotencyTests
{
    [Fact]
    public async Task CleanupAsync_SameMessageTwice_HasOneEffect()
    {
        // Arrange
        using var connection = OpenDatabase();
        await using var services = CreateServices(connection);
        var quoteId = await AddQuoteInCollectionAsync(services);
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message(quoteId, $"quote-deleted-{quoteId}", receiver);
        var handler = CreateHandler(services);

        // Act
        await handler.CleanupAsync(args, 1);
        await handler.CleanupAsync(args, 2);

        // Assert
        await receiver.Received(2).CompleteMessageAsync(args.Message, Arg.Any<CancellationToken>());
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        (await db.ProcessedMessages.CountAsync()).Should().Be(1);
        (await db.Collections.SingleAsync()).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CleanupAsync_SaveFails_LeavesNoRowAndKeepsTheQuote()
    {
        // Arrange
        using var connection = OpenDatabase();
        await using var services = CreateServices(connection);
        var quoteId = await AddQuoteInCollectionAsync(services);
        using var trigger = connection.CreateCommand();
        trigger.CommandText =
            "CREATE TRIGGER fail_mark BEFORE INSERT ON ProcessedMessages BEGIN SELECT RAISE(ABORT, 'boom'); END";
        trigger.ExecuteNonQuery();
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message(quoteId, $"quote-deleted-{quoteId}", receiver);

        // Act
        await CreateHandler(services).CleanupAsync(args, 1);

        // Assert
        await receiver.Received(1).AbandonMessageAsync(
            args.Message, Arg.Any<IDictionary<string, object>>(), Arg.Any<CancellationToken>());
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        (await db.ProcessedMessages.CountAsync()).Should().Be(0);
        (await db.Collections.SingleAsync()).Items.Should().ContainSingle(i => i.QuoteId == quoteId);
    }

    [Fact]
    public async Task Handlers_SameMessageIdOnBothSubscriptions_BothProcessIt()
    {
        // Arrange
        using var connection = OpenDatabase();
        await using var services = CreateServices(connection);
        var quoteId = await AddQuoteInCollectionAsync(services);
        var args = Message(quoteId, $"quote-deleted-{quoteId}", Substitute.For<ServiceBusReceiver>());
        var handler = CreateHandler(services);

        // Act
        await handler.AuditAsync(args);
        await handler.CleanupAsync(args, 1);

        // Assert
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var rows = await db.ProcessedMessages.Select(m => m.Subscription).ToListAsync();
        rows.Should().BeEquivalentTo("audit", "cleanup");
        (await db.Collections.SingleAsync()).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CleanupAsync_NoMessageId_DeadLetters()
    {
        // Arrange
        using var connection = OpenDatabase();
        await using var services = CreateServices(connection);
        var receiver = Substitute.For<ServiceBusReceiver>();
        var args = Message(1, "", receiver);

        // Act
        await CreateHandler(services).CleanupAsync(args, 1);

        // Assert
        await receiver.Received(1).DeadLetterMessageAsync(
            args.Message, "MissingMessageId", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private static SqliteConnection OpenDatabase()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new QuoteDbContext(
            new DbContextOptionsBuilder<QuoteDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        return connection;
    }

    private static ServiceProvider CreateServices(SqliteConnection connection) =>
        new ServiceCollection()
            .AddDbContext<QuoteDbContext>(o => o.UseSqlite(connection))
            .AddScoped<ICollectionRepository, CollectionRepository>()
            .AddScoped<IProcessedMessageStore, ProcessedMessageStore>()
            .AddSingleton<IClock>(new FakeClock(DateTimeOffset.UnixEpoch))
            .BuildServiceProvider();

    private static async Task<int> AddQuoteInCollectionAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var user = User.Create("ada@test.local", "not-a-real-hash", DateTimeOffset.UnixEpoch);
        db.Users.Add(user);
        var quote = Quote.Create("Ada", "Hello", DateTime.UnixEpoch, user.Id).Quote!; // ! is safe: valid input
        db.Quotes.Add(quote);
        await db.SaveChangesAsync();

        var collection = new Collection("Favourites", user.Id);
        collection.AddItem(quote.Id, DateTimeOffset.UnixEpoch);
        db.Collections.Add(collection);
        await db.SaveChangesAsync();
        return quote.Id;
    }

    private static ProcessMessageEventArgs Message(int quoteId, string messageId, ServiceBusReceiver receiver) =>
        new(ServiceBusModelFactory.ServiceBusReceivedMessage(
                body: BinaryData.FromObjectAsJson(new QuoteDeleted(quoteId)), messageId: messageId, deliveryCount: 1),
            receiver, CancellationToken.None);

    private static QuoteDeletedHandler CreateHandler(IServiceProvider services) =>
        new(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<QuoteDeletedHandler>.Instance);
}
