using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class EntraOptionsValidatorTests
{
    [Fact]
    public void Validate_BothValuesAreGuids_Succeeds()
    {
        // Arrange
        var options = new EntraOptions
        {
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222",
        };
        var validator = new EntraOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void Validate_BadTenantId_FailsWithTenantMessage(string tenantId)
    {
        // Arrange
        var options = new EntraOptions
        {
            TenantId = tenantId,
            ClientId = "22222222-2222-2222-2222-222222222222",
        };
        var validator = new EntraOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Be("Entra:TenantId must be a GUID.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("my-client-app")]
    public void Validate_BadClientId_FailsWithClientMessage(string clientId)
    {
        // Arrange
        var options = new EntraOptions
        {
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = clientId,
        };
        var validator = new EntraOptionsValidator();

        // Act
        var result = validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Be("Entra:ClientId must be a GUID.");
    }
}
