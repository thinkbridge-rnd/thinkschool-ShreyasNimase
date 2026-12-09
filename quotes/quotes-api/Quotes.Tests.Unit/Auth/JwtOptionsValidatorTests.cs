using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class JwtOptionsValidatorTests
{
    [Fact]
    public void Validate_ValidOptions_Succeeds()
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7,
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "quotes-clients", 15, 7, "Jwt:Issuer is required.")]
    [InlineData("quotes-api", "  ", 15, 7, "Jwt:Audience is required.")]
    [InlineData("quotes-api", "quotes-clients", 0, 7, "Jwt:AccessTokenMinutes must be positive.")]
    [InlineData("quotes-api", "quotes-clients", 15, -1, "Jwt:RefreshTokenDays must be positive.")]
    public void Validate_OneRuleBroken_FailsWithThatMessage(
        string issuer, string audience, int accessMinutes, int refreshDays, string expectedMessage)
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = issuer,
            Audience = audience,
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenMinutes = accessMinutes,
            RefreshTokenDays = refreshDays,
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Be(expectedMessage);
    }

    [Fact]
    public void Validate_KeyTooShort_FailsWithGetKeyBytesMessage()
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[16]),
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7,
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("at least 32 bytes");
    }

    [Fact]
    public void Validate_EverythingMissing_ReportsAllFailures()
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = "",
            Audience = "",
            Key = "",
            AccessTokenMinutes = 0,
            RefreshTokenDays = 0,
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().HaveCount(5);
    }
}
