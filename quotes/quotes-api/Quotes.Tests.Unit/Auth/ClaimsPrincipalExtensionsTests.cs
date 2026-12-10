using System.Security.Claims;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class ClaimsPrincipalExtensionsTests
{
    [Theory]
    [InlineData("user-1", null, "user-1")]      // local token: sub
    [InlineData(null, "entra-1", "entra-1")]    // Entra token: oid
    [InlineData("user-1", "entra-1", "user-1")] // both: sub wins (decides who owns a quote)
    [InlineData(null, null, null)]              // neither: no identity
    public void GetUserId_GivenSubAndOid_ReturnsExpectedId(string? sub, string? oid, string? expected)
    {
        // Arrange
        var claims = new List<Claim>();
        if (sub is not null) claims.Add(new Claim("sub", sub));
        if (oid is not null) claims.Add(new Claim("oid", oid));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims));

        // Act
        var userId = user.GetUserId();

        // Assert
        userId.Should().Be(expected);
    }
}
