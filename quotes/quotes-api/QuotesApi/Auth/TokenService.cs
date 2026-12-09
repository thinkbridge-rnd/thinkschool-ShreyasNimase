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
    private readonly JwtOptions _options;
    private readonly IClock _clock;
    private readonly SigningCredentials _signingCredentials;
    private readonly JsonWebTokenHandler _handler = new();

    public TokenService(IOptions<JwtOptions> options, IClock clock)
    {
        _options = options.Value;
        _clock = clock;

        // Decode and check the key once; GetKeyBytes throws if it's missing or under 256 bits.
        var key = new SymmetricSecurityKey(_options.GetKeyBytes());
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public TokenPair CreateTokens(User user)
    {
        var now = _clock.UtcNow.UtcDateTime;   // IClock lets tests mint already-expired tokens
        var lifetime = TimeSpan.FromMinutes(_options.AccessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                // Every local user may read and write quotes. Two claims with the same type
                // become a JSON array in the token: "scope": ["quotes.read", "quotes.write"].
                new Claim("scope", Policies.ScopeRead),
                new Claim("scope", Policies.ScopeWrite),
            ]),
            SigningCredentials = _signingCredentials,
        };

        var accessToken = _handler.CreateToken(descriptor);

        // Opaque random string, not a JWT. Storing it and a /refresh endpoint are a later piece.
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        return new TokenPair(accessToken, refreshToken, (int)lifetime.TotalSeconds);
    }
}
