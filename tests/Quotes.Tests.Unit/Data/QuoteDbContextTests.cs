using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace Quotes.Tests.Unit.Data;

public class QuoteDbContextTests
{
    private static QuoteDbContext NewInMemoryDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<QuoteDbContext>()
            .UseSqlite(connection, contextOwnsConnection: true)
            .Options;
        var db = new QuoteDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public async Task CreatedAtUtc_ReadFromDatabase_HasUtcKind()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var createdAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
        db.Quotes.Add(Quote.Create("Ada", "Hello", createdAt, "user-1").Quote!);   // valid input, so never null
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Act
        var quote = await db.Quotes.SingleAsync();

        // Assert
        quote.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        quote.CreatedAtUtc.Should().Be(createdAt);
    }

    [Fact]
    public async Task AddedAt_ReadFromDatabase_HasUtcKind()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var addedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var collection = new Collection("Favourites", "user-1");
        collection.AddItem(1, addedAt);
        db.Collections.Add(collection);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Act
        var saved = await db.Collections.SingleAsync();

        // Assert
        var item = saved.Items.Should().ContainSingle().Subject;
        item.AddedAt.Kind.Should().Be(DateTimeKind.Utc);
        item.AddedAt.Should().Be(addedAt.UtcDateTime);
    }
}
