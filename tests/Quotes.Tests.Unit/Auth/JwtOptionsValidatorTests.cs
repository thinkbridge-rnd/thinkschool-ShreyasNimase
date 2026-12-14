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
            AccessTokenLifetime = TimeSpan.FromMinutes(15),
            RefreshTokenLifetime = TimeSpan.FromDays(7),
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
    [InlineData("quotes-api", "quotes-clients", 0, 7, "Jwt:AccessTokenLifetime must be positive.")]
    [InlineData("quotes-api", "quotes-clients", 15, -1, "Jwt:RefreshTokenLifetime must be positive.")]
    public void Validate_OneRuleBroken_FailsWithThatMessage(
        string issuer, string audience, int accessMinutes, int refreshDays, string expectedMessage)
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = issuer,
            Audience = audience,
            Key = Convert.ToBase64String(new byte[32]),
            // [InlineData] only takes constants, so the TimeSpans are built here.
            AccessTokenLifetime = TimeSpan.FromMinutes(accessMinutes),
            RefreshTokenLifetime = TimeSpan.FromDays(refreshDays),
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
            AccessTokenLifetime = TimeSpan.FromMinutes(15),
            RefreshTokenLifetime = TimeSpan.FromDays(7),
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
            AccessTokenLifetime = TimeSpan.Zero,
            RefreshTokenLifetime = TimeSpan.Zero,
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().HaveCount(5);
    }

    [Theory]
    [InlineData("7.00:00:00")]   // equal to refresh: useless
    [InlineData("15")]           // the typo: meant 15 minutes, TimeSpan reads 15 DAYS
    public void Validate_AccessNotShorterThanRefresh_Fails(string access)
    {
        // Arrange
        var options = new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenLifetime = TimeSpan.Parse(access),   // the same parser the config binder uses
            RefreshTokenLifetime = TimeSpan.FromDays(7),
        };
        var validator = new JwtOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle()
            .Which.Should().Be("Jwt:AccessTokenLifetime must be shorter than Jwt:RefreshTokenLifetime.");
    }
}
