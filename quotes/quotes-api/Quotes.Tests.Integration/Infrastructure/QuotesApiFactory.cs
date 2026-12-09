using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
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

// Boots the REAL app in memory (TestServer: no port, no network). Only two things are swapped:
// the database (in-memory SQLite) and IClock (a fake). Routing, auth, policies, model binding,
// EF Core, migrations and ProblemDetails all stay real.
//
// One factory = one connection = one database. Every test creates its own factory, so no test
// can see another test's rows.
public sealed class QuotesApiFactory : WebApplicationFactory<Program>
{
    // Fixed 256-bit test key, so tests never depend on anyone's user-secrets (CI has none).
    public static readonly string TestJwtKey =
        Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    // An in-memory SQLite database exists only while a connection to it is open. We open one here
    // and keep it open for the factory's lifetime; every DbContext in the app reuses it.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public QuotesApiFactory()
    {
        _connection.Open();
    }

    // Starts at the REAL current time, captured once. TokenService stamps iat/exp from IClock, but
    // JwtBearer validates exp/nbf against real time: a clock far from "now" would make every token
    // look expired (or not yet valid) -> 401. Whole seconds, because JWT times are whole seconds.
    public FakeClock Clock { get; } = new(TruncateToSeconds(DateTimeOffset.UtcNow));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");            // not Development: skips UserSeeder and user-secrets
        builder.UseSetting("Jwt:Key", TestJwtKey);

        // Runs AFTER Program.cs registered its services, so we remove the real ones and add ours.
        builder.ConfigureTestServices(services =>
        {
            // Both must go. Since EF Core 9, AddDbContext also registers an
            // IDbContextOptionsConfiguration<T>; if it stays, the app's UseSqlite("quotes.db")
            // is applied too and the tests silently hit the real file.
            services.RemoveAll<DbContextOptions<QuoteDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QuoteDbContext>>();
            services.AddDbContext<QuoteDbContext>(o => o.UseSqlite(_connection));

            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }

    // ---- helpers ----

    public async Task<User> CreateUserAsync(string email, string password)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        // workFactor 4 = the minimum; keeps tests fast. Production uses the default (11).
        var user = User.Create(email, BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4));
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    // A client that sends a Bearer token for this user.
    // No scopes given: the app's own TokenService mints it (read + write, like a real login).
    // Scopes given: a valid token carrying ONLY those scopes, e.g. read-only -> 403 on writes.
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

    // Close the connection last: that is what deletes the in-memory database.
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
