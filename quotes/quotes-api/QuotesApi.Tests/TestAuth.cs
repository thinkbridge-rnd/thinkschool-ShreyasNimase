using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Time;

namespace QuotesApi.Tests;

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
        var options = services.GetRequiredService<IOptions<JwtOptions>>();
        return new TokenService(options, clock ?? new SystemClock()).CreateTokens(user).AccessToken;
    }
}
