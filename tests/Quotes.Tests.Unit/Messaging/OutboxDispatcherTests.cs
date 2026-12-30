using Azure.Messaging.ServiceBus;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuotesApi.Data;
using QuotesApi.Messaging;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace Quotes.Tests.Unit.Messaging;

public class OutboxDispatcherTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DispatchAsync_PublishFails_LeavesRowUnsent()
    {
        // Arrange
        using var connection = OpenDatabaseWithUnsentRow(7);
        var publisher = Substitute.For<IQuoteDeletedPublisher>();
        publisher.PublishAsync(7, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("down")));

        // Act
        await DispatchOnceAsync(connection, publisher);

        // Assert
        var row = await ReadRowAsync(connection);
        row.SentAtUtc.Should().BeNull();
        row.Attempts.Should().Be(1);
        row.LastError.Should().Be("InvalidOperationException");
    }

    [Fact]
    public async Task DispatchAsync_AfterFailure_SendsOnNextPass()
    {
        // Arrange
        using var connection = OpenDatabaseWithUnsentRow(7);
        var publisher = Substitute.For<IQuoteDeletedPublisher>();
        publisher.PublishAsync(7, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("down")), Task.CompletedTask);

        // Act
        await DispatchOnceAsync(connection, publisher);
        await DispatchOnceAsync(connection, publisher);
        await DispatchOnceAsync(connection, publisher);

        // Assert
        await publisher.Received(2).PublishAsync(7, Arg.Any<CancellationToken>()); // the third pass finds nothing
        var row = await ReadRowAsync(connection);
        row.SentAtUtc.Should().Be(_now.UtcDateTime);
        row.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task DispatchAsync_SaveFailsAfterPublish_SendsSameMessageAgain()
    {
        // Arrange
        using var connection = OpenDatabaseWithUnsentRow(7);
        var sentIds = new List<string>();
        var sender = Substitute.For<ServiceBusSender>();
        sender.SendMessageAsync(Arg.Do<ServiceBusMessage>(m => sentIds.Add(m.MessageId)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var publisher = new ServiceBusQuoteDeletedPublisher(
            sender, NullLogger<ServiceBusQuoteDeletedPublisher>.Instance);
        Execute(connection,
            "CREATE TRIGGER fail_mark BEFORE UPDATE ON OutboxMessages BEGIN SELECT RAISE(ABORT, 'boom'); END");

        // Act
        var firstPass = () => DispatchOnceAsync(connection, publisher);
        await firstPass.Should().ThrowAsync<DbUpdateException>();
        var afterCrash = await ReadRowAsync(connection);
        Execute(connection, "DROP TRIGGER fail_mark");
        await DispatchOnceAsync(connection, publisher);

        // Assert
        afterCrash.SentAtUtc.Should().BeNull();
        sentIds.Should().Equal("quote-deleted-7", "quote-deleted-7");
        (await ReadRowAsync(connection)).SentAtUtc.Should().Be(_now.UtcDateTime);
    }

    // A new context per pass, like the relay's scope, so nothing is remembered between passes.
    private static async Task DispatchOnceAsync(SqliteConnection connection, IQuoteDeletedPublisher publisher)
    {
        await using var db = CreateContext(connection);
        var dispatcher = new OutboxDispatcher(
            new OutboxStore(db), publisher, new FakeClock(_now), NullLogger<OutboxDispatcher>.Instance);
        await dispatcher.DispatchAsync(CancellationToken.None);
    }

    private static SqliteConnection OpenDatabaseWithUnsentRow(int quoteId)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = CreateContext(connection);
        db.Database.EnsureCreated();
        db.OutboxMessages.Add(new OutboxMessage
        {
            MessageId = $"quote-deleted-{quoteId}",
            Type = "QuoteDeleted",
            Payload = $$"""{"QuoteId":{{quoteId}}}""",
            CreatedAtUtc = _now.UtcDateTime
        });
        db.SaveChanges();
        return connection;
    }

    private static async Task<OutboxMessage> ReadRowAsync(SqliteConnection connection)
    {
        await using var db = CreateContext(connection);
        return await db.OutboxMessages.AsNoTracking().SingleAsync();
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static QuoteDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<QuoteDbContext>().UseSqlite(connection).Options);
}
