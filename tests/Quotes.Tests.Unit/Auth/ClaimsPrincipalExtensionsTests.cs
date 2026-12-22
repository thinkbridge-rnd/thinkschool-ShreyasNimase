using System.Security.Claims;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Auth;

public class ClaimsPrincipalExtensionsTests
{
    private const string _subId = "11111111-1111-1111-1111-111111111111";
    private const string _appId = "22222222-2222-2222-2222-222222222222";

    [Theory]
    [InlineData(_subId, null, null, _subId)]       // local token
    [InlineData("pairwise", "oid", _appId, _appId)] // Entra token mapped to our user
    [InlineData(_subId, "oid", null, null)]         // Entra token not mapped: never fall back to sub
    [InlineData("pairwise", null, null, null)]
    [InlineData(null, null, null, null)]
    public void UserId_GivenClaims_ReturnsOurUserId(string? sub, string? oid, string? appId, string? expected)
    {
        // Arrange
        var claims = new List<Claim>();
        if (sub is not null) claims.Add(new Claim("sub", sub));
        if (oid is not null) claims.Add(new Claim("oid", oid));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims));
        if (appId is not null)
        {
            user.AddIdentity(new ClaimsIdentity(
                [new Claim(ClaimsPrincipalExtensions.AppUserIdClaim, appId)],
                ClaimsPrincipalExtensions.AppUserIdentity));
        }

        // Act
        var userId = user.UserId;

        // Assert
        userId.Should().Be(expected is null ? null : Guid.Parse(expected));
    }

    [Fact]
    public void UserId_AppUserClaimInsideTheToken_IsIgnored()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("oid", "oid"), new Claim(ClaimsPrincipalExtensions.AppUserIdClaim, _appId)]));

        // Act
        var userId = user.UserId;

        // Assert
        userId.Should().BeNull();
    }
}
