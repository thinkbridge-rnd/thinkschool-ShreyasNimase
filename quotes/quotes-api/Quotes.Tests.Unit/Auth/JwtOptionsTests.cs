using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class JwtOptionsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetKeyBytes_BlankKey_ThrowsInvalidOperationException(string key)
    {
        // Arrange
        var options = new JwtOptions { Key = key };

        // Act
        var act = () => options.GetKeyBytes();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("Jwt:Key is not configured*");
    }

    [Fact]
    public void GetKeyBytes_NotBase64_ThrowsInvalidOperationException()
    {
        // Arrange
        var options = new JwtOptions { Key = "this is not base64!" };

        // Act
        var act = () => options.GetKeyBytes();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("Jwt:Key must be a base64 string.");
    }

    [Fact]
    public void GetKeyBytes_31ByteKey_ThrowsInvalidOperationException()
    {
        // Arrange
        var options = new JwtOptions { Key = Convert.ToBase64String(new byte[31]) };

        // Act
        var act = () => options.GetKeyBytes();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*at least 32 bytes*got 31*");
    }

    [Fact]
    public void GetKeyBytes_32ByteKey_ReturnsDecodedBytes()
    {
        // Arrange
        var keyBytes = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        var options = new JwtOptions { Key = Convert.ToBase64String(keyBytes) };

        // Act
        var result = options.GetKeyBytes();

        // Assert
        result.Should().Equal(keyBytes);
    }
}
