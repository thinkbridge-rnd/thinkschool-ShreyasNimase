using QuotesApi.Models;

namespace Quotes.Tests.Unit.Models;

public class UserTests
{
    [Fact]
    public void Create_MixedCaseEmailWithSpaces_StoresTrimmedLowerCaseEmail()
    {
        // Arrange
        var email = "  Ana@Example.COM ";

        // Act
        var user = User.Create(email, "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Assert
        user.Email.Should().Be("ana@example.com");
        user.PasswordHash.Should().Be("bcrypt-hash");
    }

    [Theory]
    [InlineData(null, "Email must be 1 to 256 characters.")]
    [InlineData("", "Email must be 1 to 256 characters.")]
    [InlineData("   ", "Email must be 1 to 256 characters.")]
    [InlineData("ana.example.com", "Email must contain '@'.")]
    public void Create_InvalidEmail_ThrowsDomainException(string? email, string expectedMessage)
    {
        // Arrange
        var passwordHash = "bcrypt-hash";

        // Act
        var act = () => User.Create(email, passwordHash, DateTimeOffset.UnixEpoch);

        // Assert
        act.Should().Throw<DomainException>().WithMessage(expectedMessage);
    }

    [Fact]
    public void Create_EmailOf257Chars_ThrowsDomainException()
    {
        // Arrange
        var email = new string('a', User.MaxEmailLength - "@x.io".Length + 1) + "@x.io";

        // Act
        var act = () => User.Create(email, "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Assert
        email.Should().HaveLength(257);
        act.Should().Throw<DomainException>().WithMessage("Email must be 1 to 256 characters.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankPasswordHash_ThrowsDomainException(string? passwordHash)
    {
        // Arrange
        var email = "ana@example.com";

        // Act
        var act = () => User.Create(email, passwordHash, DateTimeOffset.UnixEpoch);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("Password hash is required.");
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  Ana@Example.com  ", "ana@example.com")]
    public void NormalizeEmail_AnyInput_ReturnsTrimmedLowerCase(string? email, string expected)
    {
        // Arrange

        // Act
        var result = User.NormalizeEmail(email);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void CreateFromEntra_ValidObjectId_HasNoEmailOrPassword()
    {
        // Arrange
        var objectId = Guid.NewGuid();

        // Act
        var user = User.CreateFromEntra(objectId, "  Ana  ", DateTimeOffset.UnixEpoch);

        // Assert
        user.EntraObjectId.Should().Be(objectId);
        user.DisplayName.Should().Be("Ana");
        user.Email.Should().BeNull();
        user.PasswordHash.Should().BeNull();
        user.IsActive.Should().BeTrue();
    }

    [Fact]
    public void CreateFromEntra_EmptyObjectId_ThrowsDomainException()
    {
        // Arrange
        var objectId = Guid.Empty;

        // Act
        var act = () => User.CreateFromEntra(objectId, "Ana", DateTimeOffset.UnixEpoch);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("EntraObjectId is required.");
    }
}
