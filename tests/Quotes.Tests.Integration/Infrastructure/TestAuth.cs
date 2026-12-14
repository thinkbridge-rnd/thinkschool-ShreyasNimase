using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Time;

namespace Quotes.Tests.Integration.Infrastructure;

public static class TestAuth
{
    // Fixed 256-bit test key, so tests never depend on anyone's user-secrets (CI has none).
    public static readonly string Key =
        Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    // A test host with its own SQLite file and the test signing key.
    public static WebApplicationFactory<Program> CreateFactory(Action<IServiceCollection>? configureServices = null)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:Quotes", $"Data Source={dbPath};Pooling=False");
                builder.UseSetting("Jwt:Key", Key);
                // This host runs as Development, so it loads user-secrets: switch Azure off explicitly,
                // or tests would need `az login` and would send test traffic to App Insights.
                builder.UseSetting("KeyVault:Uri", "");
                builder.UseSetting("ApplicationInsights:ConnectionString", "");
                if (configureServices is not null)
                    builder.ConfigureTestServices(configureServices);
            });
    }

    public static async Task<User> AddUserAsync(IServiceProvider services, string email, string password)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        // workFactor 4 = the minimum; keeps tests fast. Production uses the default (11).
        var user = User.Create(email, BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4));
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    // Mints an access token with the app's own JwtOptions. The clock defaults to the REAL one:
    // the server checks exp/nbf against real time, not IClock, so a fake future clock would
    // make a token that is "not yet valid".
    public static string MintToken(IServiceProvider services, User user, IClock? clock = null)
    {
        var options = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        return new TokenService(options, clock ?? new SystemClock()).CreateTokens(user).AccessToken;
    }

    // A valid local token (right key, issuer, audience, lifetime) carrying ONLY the scopes given.
    // TokenService always grants read+write, so this is how a test gets "logged in, but not allowed":
    // authentication passes, the policy fails -> 403, not 401.
    public static string MintTokenWithScopes(IServiceProvider services, User user, params string[] scopes)
    {
        var o = services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var now = DateTime.UtcNow;

        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Sub, user.Id.ToString()) };
        claims.AddRange(scopes.Select(s => new Claim("scope", s)));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Issuer,
            Audience = o.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(o.GetKeyBytes()), SecurityAlgorithms.HmacSha256),
        });
    }
}
