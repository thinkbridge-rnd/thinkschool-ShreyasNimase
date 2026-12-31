using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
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
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddOptions<EntraOptions>()
            .Bind(configuration.GetSection(EntraOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EntraOptions>, EntraOptionsValidator>();

        services.AddAuthentication(AuthSchemes.Selector)
            .AddJwtBearer(AuthSchemes.Local)
            .AddJwtBearer(AuthSchemes.Entra)
            .AddPolicyScheme(AuthSchemes.Selector, "Local or Entra", o =>
            {
                // Reading "iss" unverified is safe: it only picks the handler, which then validates everything.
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
                                // Malformed token: fall through to Local so junk gets a 401, not a 500.
                            }
                        }
                    }

                    return AuthSchemes.Local;
                };
            });

        // Same JwtOptions as TokenService, so the signing and validation keys can't differ.
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Local)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var o = jwt.Value;
                bearer.MapInboundClaims = false;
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

        services.AddOptions<JwtBearerOptions>(AuthSchemes.Entra)
            .Configure<IOptions<EntraOptions>, IHttpClientFactory>((bearer, entra, factory) =>
            {
                var e = entra.Value;
                bearer.Authority = e.Authority;
                bearer.Backchannel = factory.CreateClient(ResilienceExtensions.EntraBackchannel);
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = e.Issuer,
                    ValidateAudience = true,
                    // v2 tokens carry the client ID; some clients request the api:// URI.
                    ValidAudiences = [e.ClientId, $"api://{e.ClientId}"],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),   // Microsoft's clock isn't ours; 0 is too strict
                    ValidateIssuerSigningKey = true,
                };
            });

        services.AddAuthorizationBuilder()
            // Secure by default: public endpoints must opt out with .AllowAnonymous().
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())

            .AddPolicy(Policies.CanWriteQuotes, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasWriteScope(ctx.User) && HasUserId(ctx.User)))

            .AddPolicy(Policies.CanDeleteOwnQuote, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new QuoteOwnerRequirement()))

            .AddPolicy(Policies.CanEditOwnCollection, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasWriteScope(ctx.User) && HasUserId(ctx.User))
                .AddRequirements(new CollectionOwnerRequirement()))

            // Reading your own collection must not demand quotes.write.
            .AddPolicy(Policies.CanReadOwnCollection, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasUserId(ctx.User))
                .AddRequirements(new CollectionOwnerRequirement()))

            // No owner requirement: this route has no {id}, so CollectionOwnerHandler would always refuse.
            .AddPolicy(Policies.CanListOwnCollections, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasUserId(ctx.User)));

        services.AddHttpContextAccessor();
        services.AddScoped<IClaimsTransformation, EntraUserClaimsTransformation>();
        services.AddScoped<IAuthorizationHandler, QuoteOwnerHandler>();
        services.AddScoped<IAuthorizationHandler, CollectionOwnerHandler>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        return services;
    }

    // Local tokens use one "scope" claim per value; Entra sends "scp" as one space-separated string.
    private static bool HasWriteScope(ClaimsPrincipal user) => user.Claims
        .Where(c => c.Type is "scope" or "scp")
        .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .Contains(Policies.ScopeWrite);

    private static bool HasUserId(ClaimsPrincipal user) => user.UserId is not null;
}
