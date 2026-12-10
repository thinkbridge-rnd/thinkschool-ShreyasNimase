using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Quotes.Tests.Unit.TestDoubles;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Models;

namespace Quotes.Tests.Unit.Auth;

public class RefreshTokenServiceTests
{
    // Each test calls this itself. It opens a private SQLite database in memory (the same
    // provider as production) that lives until the context, which owns the connection, is disposed.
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
    public async Task RotateAsync_UnknownToken_ReturnsInvalid()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        var tokens = Substitute.For<ITokenService>();
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        // Act
        var result = await sut.RotateAsync("never-issued", CancellationToken.None);

        // Assert
        result.Status.Should().Be(RefreshStatus.Invalid);
        tokens.DidNotReceive().CreateTokens(Arg.Any<User>());
    }

    [Fact]
    public async Task RotateAsync_ValidToken_ReturnsSuccessAndMarksOldTokenReplaced()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var tokens = Substitute.For<ITokenService>();
        tokens.CreateTokens(Arg.Any<User>()).Returns(new TokenPair("access", "refresh-2", 900));
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        var user = User.Create("ana@example.com", "bcrypt-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var oldToken = RefreshToken.Create(RefreshTokenService.Hash("refresh-1"), user.Id, Guid.NewGuid(), now, now.AddDays(7));
        db.RefreshTokens.Add(oldToken);
        await db.SaveChangesAsync();

        // Act
        var result = await sut.RotateAsync("refresh-1", CancellationToken.None);

        // Assert
        result.Status.Should().Be(RefreshStatus.Success);
        result.Tokens!.RefreshToken.Should().Be("refresh-2");
        oldToken.ReplacedByTokenHash.Should().Be(RefreshTokenService.Hash("refresh-2"));
        oldToken.RevokedAt.Should().Be(now);
        var newToken = await db.RefreshTokens.SingleAsync(t => t.TokenHash == RefreshTokenService.Hash("refresh-2"));
        newToken.FamilyId.Should().Be(oldToken.FamilyId);
        newToken.ExpiresAt.Should().Be(now.AddDays(7));
    }

    [Fact]
    public async Task RotateAsync_ReusedRotatedToken_RevokesWholeFamily()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var tokens = Substitute.For<ITokenService>();
        tokens.CreateTokens(Arg.Any<User>()).Returns(new TokenPair("access", "refresh-2", 900));
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        var user = User.Create("ana@example.com", "bcrypt-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var familyId = Guid.NewGuid();
        db.RefreshTokens.Add(RefreshToken.Create(RefreshTokenService.Hash("refresh-1"), user.Id, familyId, now, now.AddDays(7)));
        await db.SaveChangesAsync();

        // The real user rotates refresh-1 and now holds refresh-2.
        var firstRotation = await sut.RotateAsync("refresh-1", CancellationToken.None);
        firstRotation.Status.Should().Be(RefreshStatus.Success);
        clock.UtcNow = now.AddMinutes(5);

        // Act: a thief replays the old refresh-1.
        var result = await sut.RotateAsync("refresh-1", CancellationToken.None);

        // Assert
        result.Status.Should().Be(RefreshStatus.ReuseDetected);
        result.Tokens.Should().BeNull();
        var family = await db.RefreshTokens.Where(t => t.FamilyId == familyId).ToListAsync();
        family.Should().HaveCount(2);
        family.Should().OnlyContain(t => t.IsRevoked);
    }

    [Fact]
    public async Task RotateAsync_ClockPastExpiry_ReturnsInvalid()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var tokens = Substitute.For<ITokenService>();
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        var user = User.Create("ana@example.com", "bcrypt-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        db.RefreshTokens.Add(RefreshToken.Create(RefreshTokenService.Hash("refresh-1"), user.Id, Guid.NewGuid(), now, now.AddDays(7)));
        await db.SaveChangesAsync();

        clock.UtcNow = now.AddDays(7);   // exactly at expiry counts as expired

        // Act
        var result = await sut.RotateAsync("refresh-1", CancellationToken.None);

        // Assert
        result.Status.Should().Be(RefreshStatus.Invalid);
        tokens.DidNotReceive().CreateTokens(Arg.Any<User>());
    }

    [Fact]
    public async Task RotateAsync_RevokedToken_ReturnsInvalid()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var tokens = Substitute.For<ITokenService>();
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        var user = User.Create("ana@example.com", "bcrypt-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var token = RefreshToken.Create(RefreshTokenService.Hash("refresh-1"), user.Id, Guid.NewGuid(), now, now.AddDays(7));
        token.Revoke(now);   // logged out
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        // Act
        var result = await sut.RotateAsync("refresh-1", CancellationToken.None);

        // Assert
        result.Status.Should().Be(RefreshStatus.Invalid);
    }

    [Fact]
    public async Task RevokeAsync_ActiveToken_SetsRevokedAtToClockTime()
    {
        // Arrange
        await using var db = NewInMemoryDb();
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var tokens = Substitute.For<ITokenService>();
        var options = new FakeOptionsSnapshot<JwtOptions>(new JwtOptions { RefreshTokenLifetime = TimeSpan.FromDays(7) });
        var sut = new RefreshTokenService(db, tokens, clock, options, NullLogger<RefreshTokenService>.Instance);

        var user = User.Create("ana@example.com", "bcrypt-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var token = RefreshToken.Create(RefreshTokenService.Hash("refresh-1"), user.Id, Guid.NewGuid(), now, now.AddDays(7));
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();
        clock.UtcNow = now.AddHours(1);

        // Act
        await sut.RevokeAsync("refresh-1", CancellationToken.None);

        // Assert
        token.RevokedAt.Should().Be(now.AddHours(1));
        token.WasRotated.Should().BeFalse();
    }

    [Fact]
    public void Hash_SameInput_ReturnsSame64CharUpperHex()
    {
        // Arrange
        var raw = "refresh-1";

        // Act
        var first = RefreshTokenService.Hash(raw);
        var second = RefreshTokenService.Hash(raw);

        // Assert
        first.Should().Be(second);
        first.Should().HaveLength(64).And.MatchRegex("^[0-9A-F]{64}$");
        RefreshTokenService.Hash("refresh-2").Should().NotBe(first);
    }
}
