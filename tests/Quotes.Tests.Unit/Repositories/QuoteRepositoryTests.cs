using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace Quotes.Tests.Unit.Repositories;

public class QuoteRepositoryTests
{
    [Fact]
    public async Task DeleteAsync_OutboxInsertFails_KeepsTheQuote()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<QuoteDbContext>().UseSqlite(connection).Options;
        await using var db = new QuoteDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var user = User.Create("ada@test.local", "not-a-real-hash", DateTimeOffset.UnixEpoch);
        db.Users.Add(user);
        var quote = Quote.Create("Ada", "Hello", DateTime.UnixEpoch, user.Id).Quote!; // ! is safe: valid input
        db.Quotes.Add(quote);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER fail_outbox BEFORE INSERT ON OutboxMessages BEGIN SELECT RAISE(ABORT, 'boom'); END");
        var repository = new QuoteRepository(
            db, new FakeClock(DateTimeOffset.UnixEpoch), NullLogger<QuoteRepository>.Instance);

        // Act
        var delete = () => repository.DeleteAsync(quote.Id, CancellationToken.None);

        // Assert
        await delete.Should().ThrowAsync<DbUpdateException>();
        await using var fresh = new QuoteDbContext(options);
        (await fresh.Quotes.CountAsync(q => q.Id == quote.Id)).Should().Be(1);
        (await fresh.OutboxMessages.CountAsync()).Should().Be(0);
    }
}
