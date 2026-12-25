using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Models;
using Serilog;
using Serilog.AspNetCore;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Hosting;

namespace Quotes.Tests.Integration.Auth;

public class EntraAuthTests
{
    private static readonly CreateQuoteRequest _newQuote = new("Ada", "Hello");

    // Stands in for Entra's private key: CI has no network to fetch JWKS.
    private static readonly RsaSecurityKey _fakeEntraKey = new(RSA.Create(2048)) { KeyId = "test-entra-key" };

    private static WebApplicationFactory<Program> CreateFactory(ILogEventSink? logSink = null) =>
        TestAuth.CreateFactory(services =>
        {
            // The default is the static Log.Logger, which test hosts running in parallel overwrite.
            if (logSink is not null)
            {
                var logger = new LoggerConfiguration().WriteTo.Sink(logSink).CreateLogger();
                services.Configure<RequestLoggingOptions>(o => o.Logger = logger);
                services.AddSingleton(new DiagnosticContext(logger));
            }

            services.AddOptions<JwtBearerOptions>(AuthSchemes.Entra)
                .PostConfigure<IOptions<EntraOptions>>((bearer, entra) =>
                {
                    var config = new OpenIdConnectConfiguration { Issuer = entra.Value.Issuer };
                    config.SigningKeys.Add(_fakeEntraKey);
                    bearer.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                });
        });

    private static EntraOptions Entra(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IOptions<EntraOptions>>().Value;

    private static string MintEntraStyleToken(string issuer, string audience, SigningCredentials credentials,
        string scp = Policies.ScopeWrite, bool includeOid = true, Guid? oid = null, string? appId = null)
    {
        var claims = new List<Claim> { new("scp", scp) };
        if (includeOid)
            claims.Add(new Claim("oid", (oid ?? Guid.NewGuid()).ToString()));
        if (appId is not null)
            claims.Add(new Claim("azp", appId));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(10),
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = credentials,
        });
    }

    private static async Task<HttpResponseMessage> PostWithToken(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.PostAsJsonAsync("/api/quotes", _newQuote);
    }

    [Fact]
    public async Task EntraToken_SignedByEntraKey_Returns201()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256));

        var response = await PostWithToken(factory, token);

        // Proves the router sent it to the Entra scheme: the local scheme can't validate RS256.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task TokenClaimingEntraIssuer_SignedWithLocalKey_Returns401()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);

        // The attack: sign with OUR key (which an insider might hold) but claim to be Entra.
        var localKey = new SymmetricSecurityKey(Convert.FromBase64String(TestAuth.Key));
        var forged = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(localKey, SecurityAlgorithms.HmacSha256));

        var response = await PostWithToken(factory, forged);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_ForAnotherApi_Returns401()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);

        var token = MintEntraStyleToken(entra.Issuer, Guid.NewGuid().ToString(),
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256));

        var response = await PostWithToken(factory, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_WithoutWriteScope_Returns403()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256), scp: Policies.ScopeRead);

        var response = await PostWithToken(factory, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_WithoutOid_Returns403()
    {
        // Arrange: genuine Entra signature and quotes.write, but no oid, so the caller has no user id.
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256), includeOid: false);

        // Act
        var response = await PostWithToken(factory, token);

        // Assert: refused at the policy (403), not blamed on the request body (400 "OwnerId is required").
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_WithSeveralScopesInOneString_Returns201()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256),
            scp: $"{Policies.ScopeRead} {Policies.ScopeWrite}");

        var response = await PostWithToken(factory, token);

        // Proves the policy splits scp on spaces. RequireClaim("scp", "quotes.write") would 403 here.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task MalformedToken_Returns401_Not500()
    {
        await using var factory = CreateFactory();

        // Looks like a JWT ("a.b.c") so CanReadToken says yes, but it can't be decoded.
        var response = await PostWithToken(factory, "aaa.bbb.ccc");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }


    [Fact]
    public async Task EntraToken_UsedTwice_CreatesOneUser()
    {
        // Arrange
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var objectId = Guid.NewGuid();
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256), oid: objectId);

        // Act
        var first = await PostWithToken(factory, token);
        var second = await PostWithToken(factory, token);

        // Assert
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var user = Assert.Single(await db.Users.Where(u => u.EntraObjectId != null).ToListAsync());
        Assert.Equal(objectId, user.EntraObjectId);
        Assert.All(await db.Quotes.ToListAsync(), q => Assert.Equal(user.Id, q.OwnerId));
    }

    [Fact]
    public async Task EntraToken_ForDeactivatedUser_Returns403()
    {
        // Arrange
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var objectId = Guid.NewGuid();
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256), oid: objectId);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
            var user = User.CreateFromEntra(objectId, "Ana", DateTimeOffset.UnixEpoch);
            user.Deactivate();
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        // Act
        var response = await PostWithToken(factory, token);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RequestLog_PublicReadWithEntraToken_RecordsTheCallingAppId()
    {
        // Arrange
        var appId = Guid.NewGuid().ToString();
        var logs = new CollectingSink();
        await using var factory = CreateFactory(logs);
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(_fakeEntraKey, SecurityAlgorithms.RsaSha256), appId: appId);

        // Act
        var response = await GetQuotes(factory, token);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var property = Assert.IsType<ScalarValue>((await logs.RequestLineAsync()).Properties["CallerAppId"]);
        Assert.Equal(appId, property.Value);
    }

    [Fact]
    public async Task RequestLog_PublicReadWithoutToken_HasNoCallingAppId()
    {
        // Arrange
        var logs = new CollectingSink();
        await using var factory = CreateFactory(logs);

        // Act
        var response = await GetQuotes(factory, token: null);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await logs.RequestLineAsync()).Properties.ContainsKey("CallerAppId"));
    }

    [Fact]
    public async Task RequestLog_PublicReadWithForgedToken_HasNoCallingAppId()
    {
        // Arrange
        var logs = new CollectingSink();
        await using var factory = CreateFactory(logs);
        var entra = Entra(factory);
        var localKey = new SymmetricSecurityKey(Convert.FromBase64String(TestAuth.Key));
        var forged = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(localKey, SecurityAlgorithms.HmacSha256), appId: Guid.NewGuid().ToString());

        // Act
        var response = await GetQuotes(factory, forged);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await logs.RequestLineAsync()).Properties.ContainsKey("CallerAppId"));
    }

    private static async Task<HttpResponseMessage> GetQuotes(WebApplicationFactory<Program> factory, string? token)
    {
        var client = factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync("/api/quotes");
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly TaskCompletionSource<LogEvent> _requestLine = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Emit(LogEvent logEvent)
        {
            if (logEvent.Properties.ContainsKey("RequestPath") && logEvent.Properties.ContainsKey("Elapsed"))
                _requestLine.TrySetResult(logEvent);
        }

        // The line is written after the response is sent, so the test has to wait for it.
        public Task<LogEvent> RequestLineAsync() => _requestLine.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
