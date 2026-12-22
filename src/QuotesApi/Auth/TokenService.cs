using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Models;
using QuotesApi.Time;

namespace QuotesApi.Auth;

public sealed class TokenService : ITokenService
{
    private readonly IOptionsMonitor<JwtOptions> _monitor;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly IClock _clock;
    private readonly SigningCredentials _signingCredentials;
    private readonly JsonWebTokenHandler _handler = new();

    public TokenService(IOptionsMonitor<JwtOptions> monitor, IClock clock)
    {
        _monitor = monitor;
        _clock = clock;

        // Read once: the JwtBearer handler also reads them at startup, so a live change would sign tokens it rejects.
        var o = monitor.CurrentValue;
        _issuer = o.Issuer;
        _audience = o.Audience;

        var key = new SymmetricSecurityKey(o.GetKeyBytes());
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public TokenPair CreateTokens(User user)
    {
        var now = _clock.UtcNow.UtcDateTime;
        // Read per call so a lifetime change applies without restart; validation uses each token's own exp.
        var lifetime = _monitor.CurrentValue.AccessTokenLifetime;

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email,
                    user.Email ?? throw new DomainException("Only local accounts get local tokens.")),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim("scope", Policies.ScopeRead),
                new Claim("scope", Policies.ScopeWrite),
            ]),
            SigningCredentials = _signingCredentials,
        };

        var accessToken = _handler.CreateToken(descriptor);

        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        return new TokenPair(accessToken, refreshToken, (int)lifetime.TotalSeconds);
    }
}
