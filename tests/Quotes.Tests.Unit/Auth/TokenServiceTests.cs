using Microsoft.IdentityModel.JsonWebTokens;
using Quotes.Tests.Unit.TestDoubles;
using QuotesApi.Auth;
using QuotesApi.Models;

namespace Quotes.Tests.Unit.Auth;

public class TokenServiceTests
{
    [Fact]
    public void CreateTokens_WithFakeClock_ExpiresAtNowPlusLifetime()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var options = new FakeOptionsMonitor<JwtOptions>(new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenLifetime = TimeSpan.FromMinutes(15),
        });
        var sut = new TokenService(options, clock);
        var user = User.Create("ana@example.com", "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Act
        var pair = sut.CreateTokens(user);

        // Assert
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(pair.AccessToken);
        jwt.IssuedAt.Should().Be(now.UtcDateTime);
        jwt.ValidTo.Should().Be(now.AddMinutes(15).UtcDateTime);
    }

    [Theory]
    [InlineData(1, 60)]
    [InlineData(15, 900)]
    [InlineData(60, 3600)]
    public void CreateTokens_GivenAccessTokenLifetime_ExpiresInIsTotalSeconds(int minutes, int expectedSeconds)
    {
        // Arrange
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        var options = new FakeOptionsMonitor<JwtOptions>(new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenLifetime = TimeSpan.FromMinutes(minutes),
        });
        var sut = new TokenService(options, clock);
        var user = User.Create("ana@example.com", "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Act
        var pair = sut.CreateTokens(user);

        // Assert
        pair.ExpiresIn.Should().Be(expectedSeconds);
    }

    [Fact]
    public void CreateTokens_AnyUser_ContainsSubEmailAndBothScopes()
    {
        // Arrange
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        var options = new FakeOptionsMonitor<JwtOptions>(new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenLifetime = TimeSpan.FromMinutes(15),
        });
        var sut = new TokenService(options, clock);
        var user = User.Create("ana@example.com", "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Act
        var pair = sut.CreateTokens(user);

        // Assert
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(pair.AccessToken);
        jwt.Subject.Should().Be(user.Id.ToString());
        jwt.GetClaim(JwtRegisteredClaimNames.Email).Value.Should().Be("ana@example.com");
        jwt.Claims.Where(c => c.Type == "scope").Select(c => c.Value)
            .Should().BeEquivalentTo([Policies.ScopeRead, Policies.ScopeWrite]);
        jwt.Issuer.Should().Be("quotes-api");
        jwt.Audiences.Should().ContainSingle().Which.Should().Be("quotes-clients");
    }

    [Fact]
    public void CreateTokens_CalledTwice_ReturnsDifferentRefreshTokens()
    {
        // Arrange
        var clock = new FakeClock(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        var options = new FakeOptionsMonitor<JwtOptions>(new JwtOptions
        {
            Issuer = "quotes-api",
            Audience = "quotes-clients",
            Key = Convert.ToBase64String(new byte[32]),
            AccessTokenLifetime = TimeSpan.FromMinutes(15),
        });
        var sut = new TokenService(options, clock);
        var user = User.Create("ana@example.com", "bcrypt-hash", DateTimeOffset.UnixEpoch);

        // Act
        var first = sut.CreateTokens(user);
        var second = sut.CreateTokens(user);

        // Assert
        first.RefreshToken.Should().NotBe(second.RefreshToken);
        Convert.FromBase64String(first.RefreshToken).Should().HaveCount(64);
    }
}
