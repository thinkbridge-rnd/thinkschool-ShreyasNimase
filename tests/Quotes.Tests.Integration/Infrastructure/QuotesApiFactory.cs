using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Models;
using QuotesApi.Time;

namespace Quotes.Tests.Integration.Infrastructure;

public abstract class QuotesApiFactory : WebApplicationFactory<Program>
{
    // Fixed 256-bit test key, so tests never depend on anyone's user-secrets (CI has none).
    public static readonly string TestJwtKey =
        Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    // Real current time: JwtBearer validates exp/nbf against real time, so a far-off clock gives 401.
    public FakeClock Clock { get; } = new(TruncateToSeconds(DateTimeOffset.UtcNow));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");            // not Development: skips UserSeeder and user-secrets
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("ServiceBus:Namespace", "");
        builder.UseSetting("ConnectionStrings:Redis", "");

        ConfigureDatabase(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }

    protected abstract void ConfigureDatabase(IWebHostBuilder builder);

    public async Task<User> CreateUserAsync(string email, string password)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        // workFactor 4 = the minimum; keeps tests fast. Production uses the default (11).
        var user = User.Create(email, BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4), Clock.UtcNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public HttpClient CreateAuthedClient(User user, params string[]? scopes)
    {
        var token = scopes is null || scopes.Length == 0
            ? Services.GetRequiredService<ITokenService>().CreateTokens(user).AccessToken
            : MintTokenWithScopes(user, scopes);

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    private string MintTokenWithScopes(User user, string[] scopes)
    {
        var o = Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var now = Clock.UtcNow.UtcDateTime;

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

    private static DateTimeOffset TruncateToSeconds(DateTimeOffset t) =>
        new(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, t.Offset);
}
