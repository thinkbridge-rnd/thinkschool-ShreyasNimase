using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Repositories;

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

    private static async Task<User> AddOwnerAsync(QuoteDbContext db)
    {
        var user = User.Create("ana@example.com", "bcrypt-hash", DateTimeOffset.UnixEpoch);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task CreatedAtUtc_ReadFromDatabase_HasUtcKind()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var owner = await AddOwnerAsync(db);
        var createdAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
        db.Quotes.Add(Quote.Create("Ada", "Hello", createdAt, owner.Id).Quote!);   // valid input, so never null
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Act
        var quote = await db.Quotes.SingleAsync();

        // Assert
        quote.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        quote.CreatedAtUtc.Should().Be(createdAt);
    }

    [Fact]
    public async Task SaveChanges_CollectionChangedConcurrently_ThrowsAndKeepsFiftyItems()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var owner = await AddOwnerAsync(db);
        await using var otherDb = new QuoteDbContext(new DbContextOptionsBuilder<QuoteDbContext>()
            .UseSqlite(db.Database.GetDbConnection())
            .Options);
        var addedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        for (var i = 1; i <= 51; i++)
            db.Quotes.Add(Quote.Create("Ada", "Hello", addedAt.UtcDateTime, owner.Id).Quote!);   // valid input, so never null
        await db.SaveChangesAsync();
        var collection = new Collection("Favourites", owner.Id);
        for (var quoteId = 1; quoteId <= 49; quoteId++)
            collection.AddItem(quoteId, addedAt);
        db.Collections.Add(collection);
        await db.SaveChangesAsync();
        var stale = await otherDb.Collections.SingleAsync();   // read before the first request changes it
        collection.AddItem(50, addedAt);
        await db.SaveChangesAsync();
        stale.AddItem(51, addedAt);

        // Act
        var act = () => otherDb.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        db.ChangeTracker.Clear();
        (await db.Collections.SingleAsync()).Items.Should().HaveCount(50);
    }

    [Fact]
    public async Task SaveChanges_SameQuoteAddedConcurrently_ThrowsConcurrencyException()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var owner = await AddOwnerAsync(db);
        await using var otherDb = new QuoteDbContext(new DbContextOptionsBuilder<QuoteDbContext>()
            .UseSqlite(db.Database.GetDbConnection())
            .Options);
        var addedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        db.Quotes.Add(Quote.Create("Ada", "Hello", addedAt.UtcDateTime, owner.Id).Quote!);   // valid input, so never null
        var collection = new Collection("Favourites", owner.Id);
        db.Collections.Add(collection);
        await db.SaveChangesAsync();
        var stale = await otherDb.Collections.SingleAsync();
        collection.AddItem(1, addedAt);
        await db.SaveChangesAsync();
        stale.AddItem(1, addedAt);
        var repository = new CollectionRepository(otherDb);

        // Act
        var act = () => repository.UpdateAsync(stale, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task SaveChanges_UnknownOwner_ThrowsDbUpdateException()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        db.Collections.Add(new Collection("Favourites", Guid.NewGuid()));

        // Act
        var act = () => db.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task SaveChanges_ItemForMissingQuote_ThrowsDbUpdateException()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var owner = await AddOwnerAsync(db);
        var collection = new Collection("Favourites", owner.Id);
        collection.AddItem(999, new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        db.Collections.Add(collection);

        // Act
        var act = () => db.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task AddedAt_ReadFromDatabase_HasUtcKind()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var owner = await AddOwnerAsync(db);
        var addedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        db.Quotes.Add(Quote.Create("Ada", "Hello", addedAt.UtcDateTime, owner.Id).Quote!);   // valid input, so never null
        await db.SaveChangesAsync();
        var collection = new Collection("Favourites", owner.Id);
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
