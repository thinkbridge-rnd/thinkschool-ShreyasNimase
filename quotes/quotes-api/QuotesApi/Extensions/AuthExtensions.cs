using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Auth;

namespace QuotesApi.Extensions;

public static class AuthExtensions
{
    public static IServiceCollection AddJwtAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // Bind the "Jwt" section and check it when the app starts, not on the first login.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience is required.")
            .Validate(o => o.AccessTokenMinutes > 0, "Jwt:AccessTokenMinutes must be positive.")
            .Validate(o => o.RefreshTokenDays > 0, "Jwt:RefreshTokenDays must be positive.")
            .Validate(o => o.GetKeyBytes().Length >= JwtOptions.MinKeyBytes, "Jwt:Key is too short.")
            .ValidateOnStart();

        // Bind the "Entra" section. Both values are GUIDs from the app registration.
        services.AddOptions<EntraOptions>()
            .Bind(configuration.GetSection(EntraOptions.SectionName))
            .Validate(o => Guid.TryParse(o.TenantId, out _), "Entra:TenantId must be a GUID.")
            .Validate(o => Guid.TryParse(o.ClientId, out _), "Entra:ClientId must be a GUID.")
            .ValidateOnStart();

        // Two real validators plus a router. The router is the default, so every
        // RequireAuthorization() goes through it without changes to the endpoints.
        services.AddAuthentication(AuthSchemes.Selector)
            .AddJwtBearer(AuthSchemes.Local)
            .AddJwtBearer(AuthSchemes.Entra)
            .AddPolicyScheme(AuthSchemes.Selector, "Local or Entra", o =>
            {
                // Pick the validator by the token's "iss". Reading it WITHOUT checking the signature is
                // safe: this only chooses who validates. The chosen handler then checks signature,
                // issuer, audience and lifetime, so a forged "iss" just lands on a handler that rejects it.
                o.ForwardDefaultSelector = ctx =>
                {
                    string? header = ctx.Request.Headers.Authorization;
                    if (header is not null && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    {
                        var raw = header["Bearer ".Length..].Trim();
                        var handler = new JsonWebTokenHandler();
                        if (handler.CanReadToken(raw))
                        {
                            try
                            {
                                var entra = ctx.RequestServices.GetRequiredService<IOptions<EntraOptions>>().Value;
                                if (handler.ReadJsonWebToken(raw).Issuer == entra.Issuer)
                                    return AuthSchemes.Entra;
                            }
                            catch (ArgumentException)
                            {
                                // CanReadToken only checks the shape ("a.b.c"). Bad base64/JSON throws here;
                                // fall through to Local so junk gets a 401, not a 500.
                            }
                        }
                    }

                    // No token, junk, or our own token: the local handler decides (and gives the usual 401).
                    return AuthSchemes.Local;
                };
            });

        // Configure the bearer handler from the same JwtOptions the TokenService signs with,
        // so the signing key and the validation key can never differ.
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Local)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var o = jwt.Value;
                bearer.MapInboundClaims = false;   // keep "sub"/"email" as-is, no legacy XML claim names
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = o.Issuer,
                    ValidateAudience = true,
                    ValidAudience = o.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,   // default is 5 min: an expired token would still work
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(o.GetKeyBytes()),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],   // blocks alg=none / alg switching
                };
            });

        // Entra handler: no key here. Authority points at Entra's OIDC metadata, and the handler
        // downloads and caches Microsoft's public signing keys (JWKS) from it.
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Entra)
            .Configure<IOptions<EntraOptions>>((bearer, entra) =>
            {
                var e = entra.Value;
                bearer.Authority = e.Authority;
                bearer.MapInboundClaims = false;   // keep "oid"/"scp"/"tid" as-is
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = e.Issuer,   // only v2 tokens from OUR tenant
                    ValidateAudience = true,
                    // v2 tokens carry the client ID; some clients ask for the api:// URI instead.
                    ValidAudiences = [e.ClientId, $"api://{e.ClientId}"],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),   // Microsoft's clock isn't ours; 0 is too strict
                    ValidateIssuerSigningKey = true,
                };
            });

        // Authorization = "can they?". Endpoints name a policy; the rule lives only here.
        services.AddAuthorization(options =>
        {
            // Secure by default: an endpoint that names no policy still needs a logged-in user.
            // Public endpoints must opt out with .AllowAnonymous(), so a forgotten policy gives a 401,
            // not an open door. (Endpoints that name a policy use that policy instead.)
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            // Claim-based: the token must grant quotes.write. Local tokens send it as "scope"
            // (one claim per value); Entra sends "scp" as ONE space-separated string, e.g.
            // "quotes.read quotes.write". RequireClaim("scope", "quotes.write") compares the
            // whole value, so it would miss the Entra case. Split first, then look for the word.
            options.AddPolicy(Policies.CanWriteQuotes, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasWriteScope(ctx.User)));

            // Custom: "you may delete only your own quote". A claim can't say that (it depends on
            // which quote), so a requirement + handler checks it against the database.
            options.AddPolicy(Policies.CanDeleteOwnQuote, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new QuoteOwnerRequirement()));

            // Both at once: the token must grant quotes.write AND the caller must own the
            // collection in the route. All requirements in a policy must pass.
            options.AddPolicy(Policies.CanEditOwnCollection, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasWriteScope(ctx.User))
                .AddRequirements(new CollectionOwnerRequirement()));
        });

        // Scoped, not singleton: the handlers use repositories -> QuoteDbContext (one per request).
        services.AddScoped<IAuthorizationHandler, QuoteOwnerHandler>();
        services.AddScoped<IAuthorizationHandler, CollectionOwnerHandler>();
        services.AddSingleton<ITokenService, TokenService>();

        // Scoped: it uses QuoteDbContext, which lives for one HTTP request.
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        return services;
    }

    // Shared by every policy that needs quotes.write, so the Entra/local difference is handled once.
    private static bool HasWriteScope(ClaimsPrincipal user) => user.Claims
        .Where(c => c.Type is "scope" or "scp")
        .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .Contains(Policies.ScopeWrite);
}
