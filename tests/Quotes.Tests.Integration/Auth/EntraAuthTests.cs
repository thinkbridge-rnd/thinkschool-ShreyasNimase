using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;
using QuotesApi.Dtos;

namespace Quotes.Tests.Integration.Auth;

public class EntraAuthTests
{
    private static readonly CreateQuoteRequest NewQuote = new("Ada", "Hello");

    // Stands in for Microsoft's private signing key. A test can't get a real Entra token, and CI
    // has no network, so the Entra handler is told to trust this key instead of downloading JWKS.
    private static readonly RsaSecurityKey FakeEntraKey = new(RSA.Create(2048)) { KeyId = "test-entra-key" };

    private static WebApplicationFactory<Program> CreateFactory() =>
        TestAuth.CreateFactory(services =>
            services.AddOptions<JwtBearerOptions>(AuthSchemes.Entra)
                .PostConfigure<IOptions<EntraOptions>>((bearer, entra) =>
                {
                    // A static "discovery document": same issuer as the real one, but our test key.
                    var config = new OpenIdConnectConfiguration { Issuer = entra.Value.Issuer };
                    config.SigningKeys.Add(FakeEntraKey);
                    bearer.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                }));

    private static EntraOptions Entra(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IOptions<EntraOptions>>().Value;

    // An access token shaped like an Entra v2 one: iss, aud, oid, scp.
    // Entra's scp is ONE space-separated string, e.g. "quotes.read quotes.write".
    private static string MintEntraStyleToken(string issuer, string audience, SigningCredentials credentials,
        string scp = Policies.ScopeWrite, bool includeOid = true)
    {
        var claims = new List<Claim> { new("scp", scp) };
        if (includeOid)
            claims.Add(new Claim("oid", Guid.NewGuid().ToString()));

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
        return await client.PostAsJsonAsync("/api/quotes", NewQuote);
    }

    [Fact]
    public async Task EntraToken_SignedByEntraKey_Returns201()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(FakeEntraKey, SecurityAlgorithms.RsaSha256));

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
        // The router sends it to the Entra handler, which only trusts Entra's keys.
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

        // Genuinely signed by "Entra", but meant for a different API (wrong aud).
        var token = MintEntraStyleToken(entra.Issuer, Guid.NewGuid().ToString(),
            new SigningCredentials(FakeEntraKey, SecurityAlgorithms.RsaSha256));

        var response = await PostWithToken(factory, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_WithoutWriteScope_Returns403()
    {
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(FakeEntraKey, SecurityAlgorithms.RsaSha256), scp: Policies.ScopeRead);

        var response = await PostWithToken(factory, token);

        // Genuine Entra token (authentication passes), but scp lacks quotes.write.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task EntraToken_WithoutOid_Returns403()
    {
        // Arrange: genuine Entra signature and quotes.write, but no oid, so the caller has no user id.
        await using var factory = CreateFactory();
        var entra = Entra(factory);
        var token = MintEntraStyleToken(entra.Issuer, entra.ClientId,
            new SigningCredentials(FakeEntraKey, SecurityAlgorithms.RsaSha256), includeOid: false);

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
            new SigningCredentials(FakeEntraKey, SecurityAlgorithms.RsaSha256),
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
}
