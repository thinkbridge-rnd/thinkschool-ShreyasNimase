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

    public static WebApplicationFactory<Program> CreateFactory(Action<IServiceCollection>? configureServices = null)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:Quotes", $"Data Source={dbPath};Pooling=False");
                builder.UseSetting("Jwt:Key", Key);
                // Development loads user-secrets: switch Azure off so tests don't need az login or hit App Insights.
                builder.UseSetting("KeyVault:Uri", "");
                builder.UseSetting("ApplicationInsights:ConnectionString", "");
                builder.UseSetting("ServiceBus:Namespace", "");
                builder.UseSetting("ConnectionStrings:Redis", "");
                if (configureServices is not null)
                    builder.ConfigureTestServices(configureServices);
            });
    }

    public static async Task<User> AddUserAsync(IServiceProvider services, string email, string password)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        // workFactor 4 = the minimum; keeps tests fast. Production uses the default (11).
        var user = User.Create(email, BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4), new SystemClock().UtcNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    // Clock defaults to the real one: the server checks exp/nbf against real time, not IClock.
    public static string MintToken(IServiceProvider services, User user, IClock? clock = null)
    {
        var options = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        return new TokenService(options, clock ?? new SystemClock()).CreateTokens(user).AccessToken;
    }

    // TokenService always grants read+write; this mints a valid token with only the given scopes (403, not 401).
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
