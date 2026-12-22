using System.Security.Claims;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class ClaimsPrincipalExtensionsTests
{
    [Theory]
    [InlineData("user-1", null, "user-1")]
    [InlineData(null, "entra-1", "entra-1")]
    [InlineData("user-1", "entra-1", "entra-1")]
    [InlineData(null, null, null)]
    public void UserId_GivenSubAndOid_ReturnsExpectedId(string? sub, string? oid, string? expected)
    {
        // Arrange
        var claims = new List<Claim>();
        if (sub is not null) claims.Add(new Claim("sub", sub));
        if (oid is not null) claims.Add(new Claim("oid", oid));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims));

        // Act
        var userId = user.UserId;

        // Assert
        userId.Should().Be(expected);
    }
}
