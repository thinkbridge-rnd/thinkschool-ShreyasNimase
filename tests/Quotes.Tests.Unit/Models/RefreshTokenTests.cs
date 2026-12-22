using QuotesApi.Models;

namespace Quotes.Tests.Unit.Models;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid _userId = Guid.NewGuid();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankTokenHash_ThrowsDomainException(string? tokenHash)
    {
        // Arrange
        var familyId = Guid.NewGuid();

        // Act
        var act = () => RefreshToken.Create(tokenHash, _userId, familyId, _now, _now.AddDays(7));

        // Assert
        act.Should().Throw<DomainException>().WithMessage("Token hash is required.");
    }

    [Fact]
    public void Create_EmptyUserId_ThrowsDomainException()
    {
        // Arrange
        var familyId = Guid.NewGuid();

        // Act
        var act = () => RefreshToken.Create("HASH", Guid.Empty, familyId, _now, _now.AddDays(7));

        // Assert
        act.Should().Throw<DomainException>().WithMessage("UserId is required.");
    }

    [Fact]
    public void Create_EmptyFamilyId_ThrowsDomainException()
    {
        // Arrange
        var familyId = Guid.Empty;

        // Act
        var act = () => RefreshToken.Create("HASH", _userId, familyId, _now, _now.AddDays(7));

        // Assert
        act.Should().Throw<DomainException>().WithMessage("FamilyId is required.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void Create_ExpiresNotAfterCreated_ThrowsDomainException(int offsetSeconds)
    {
        // Arrange
        var expiresAt = _now.AddSeconds(offsetSeconds);

        // Act
        var act = () => RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, expiresAt);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("ExpiresAt must be after CreatedAt.");
    }

    [Fact]
    public void MarkReplaced_RevokedToken_ThrowsDomainException()
    {
        // Arrange
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, _now.AddDays(7));
        token.Revoke(_now);

        // Act
        var act = () => token.MarkReplaced(_now.AddMinutes(1), "NEW-HASH");

        // Assert
        act.Should().Throw<DomainException>().WithMessage("A revoked refresh token cannot be rotated.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MarkReplaced_BlankReplacementHash_ThrowsDomainException(string? replacementHash)
    {
        // Arrange
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, _now.AddDays(7));

        // Act
        var act = () => token.MarkReplaced(_now.AddMinutes(1), replacementHash!);

        // Assert: nothing half-applied, so the token can still be used or revoked normally.
        act.Should().Throw<DomainException>().WithMessage("Replacement token hash is required.");
        token.RevokedAt.Should().BeNull();
        token.ReplacedByTokenHash.Should().BeNull();
    }

    [Fact]
    public void MarkReplaced_ActiveToken_SetsRevokedAtAndReplacement()
    {
        // Arrange
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, _now.AddDays(7));
        var rotatedAt = _now.AddMinutes(5);

        // Act
        token.MarkReplaced(rotatedAt, "NEW-HASH");

        // Assert
        token.RevokedAt.Should().Be(rotatedAt);
        token.ReplacedByTokenHash.Should().Be("NEW-HASH");
        token.WasRotated.Should().BeTrue();
    }

    [Fact]
    public void Revoke_CalledTwice_KeepsFirstTimestamp()
    {
        // Arrange
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, _now.AddDays(7));
        var first = _now.AddMinutes(1);
        var second = _now.AddMinutes(2);

        // Act
        token.Revoke(first);
        token.Revoke(second);

        // Assert
        token.RevokedAt.Should().Be(first);
    }

    [Fact]
    public void IsActive_ExactlyAtExpiresAt_ReturnsFalse()
    {
        // Arrange
        var expiresAt = _now.AddDays(7);
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, expiresAt);

        // Act
        var active = token.IsActive(expiresAt);

        // Assert
        active.Should().BeFalse();
    }

    [Fact]
    public void IsActive_OneSecondBeforeExpiry_ReturnsTrue()
    {
        // Arrange
        var expiresAt = _now.AddDays(7);
        var token = RefreshToken.Create("HASH", _userId, Guid.NewGuid(), _now, expiresAt);

        // Act
        var active = token.IsActive(expiresAt.AddSeconds(-1));

        // Assert
        active.Should().BeTrue();
    }
}
