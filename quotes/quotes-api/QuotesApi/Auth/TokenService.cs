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

    // Singleton, so IOptionsMonitor: IOptions would freeze every value at startup, and
    // IOptionsSnapshot is scoped (a singleton can't hold it).
    public TokenService(IOptionsMonitor<JwtOptions> monitor, IClock clock)
    {
        _monitor = monitor;
        _clock = clock;

        // Issuer, audience and key are read ONCE. The JwtBearer handler (AuthExtensions) reads
        // IOptions<JwtOptions> once at startup, so if these changed live we would sign tokens
        // that our own validator rejects. Changing them needs a restart, on purpose.
        var o = monitor.CurrentValue;
        _issuer = o.Issuer;
        _audience = o.Audience;

        // Decode and check the key once; GetKeyBytes throws if it's missing or under 256 bits.
        var key = new SymmetricSecurityKey(o.GetKeyBytes());
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public TokenPair CreateTokens(User user)
    {
        var now = _clock.UtcNow.UtcDateTime;   // IClock lets tests mint already-expired tokens
        // Read on every call: edit appsettings.json and new tokens get the new lifetime, no restart.
        // Safe to change live: validation checks each token's own exp, not this setting.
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
