using Microsoft.Extensions.Options;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Endpoints;

public static class AuthEndpoints
{
    // Verified against for unknown emails so response time doesn't reveal which emails exist.
    private static readonly string _dummyHash = BCrypt.Net.BCrypt.HashPassword("dummy-password-for-timing");

    private const string _refreshCookie = "quotes_refresh";

    // The proxy and the Angular app must send the same name.
    private const string _csrfHeader = "X-Quotes-Auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/login", async (LoginRequest request, HttpContext http, IUserRepository users,
            IRefreshTokenService refreshTokens, IOptionsSnapshot<JwtOptions> jwt, IClock clock,
            CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(request.Email)) errors["email"] = ["email is required."];
            if (string.IsNullOrEmpty(request.Password)) errors["password"] = ["password is required."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var email = User.NormalizeEmail(request.Email);
            var user = await users.FindByEmailAsync(email, ct);

            if (user?.PasswordHash is null)
            {
                BCrypt.Net.BCrypt.Verify(request.Password, _dummyHash);
                return Results.Unauthorized();
            }

            if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash) || !user.IsActive)
                return Results.Unauthorized();

            user.RecordLogin(clock.UtcNow);
            await users.SaveChangesAsync(ct);

            var t = await refreshTokens.IssueAsync(user, Guid.NewGuid(), ct);
            return SignedIn(http, t, jwt.Value.RefreshTokenLifetime);
        });

        group.MapPost("/refresh", async (HttpContext http, IRefreshTokenService refreshTokens,
            IOptionsSnapshot<JwtOptions> jwt, CancellationToken ct) =>
        {
            if (!http.Request.Headers.ContainsKey(_csrfHeader)) return MissingCsrfHeader();

            var token = http.Request.Cookies[_refreshCookie];
            if (string.IsNullOrEmpty(token)) return Results.NoContent();

            var result = await refreshTokens.RotateAsync(token, ct);

            // Invalid and ReuseDetected both give a plain 401: never tell the caller why.
            if (result.Status != RefreshStatus.Success)
            {
                http.Response.Cookies.Delete(_refreshCookie, CookieSettings());
                return Results.Unauthorized();
            }

            // Success always carries tokens.
            return SignedIn(http, result.Tokens!, jwt.Value.RefreshTokenLifetime);
        });

        group.MapPost("/logout", async (HttpContext http, IRefreshTokenService refreshTokens,
            CancellationToken ct) =>
        {
            if (!http.Request.Headers.ContainsKey(_csrfHeader)) return MissingCsrfHeader();

            // 204 even for unknown tokens so it doesn't reveal which tokens exist.
            var token = http.Request.Cookies[_refreshCookie];
            if (!string.IsNullOrEmpty(token)) await refreshTokens.RevokeAsync(token, ct);

            http.Response.Cookies.Delete(_refreshCookie, CookieSettings());
            return Results.NoContent();
        });

        return app;
    }

    private static CookieOptions CookieSettings(TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        MaxAge = maxAge,
    };

    private static IResult SignedIn(HttpContext http, TokenPair tokens, TimeSpan lifetime)
    {
        http.Response.Cookies.Append(_refreshCookie, tokens.RefreshToken, CookieSettings(lifetime));
        return Results.Ok(new LoginResponse(tokens.AccessToken, tokens.ExpiresIn));
    }

    private static IResult MissingCsrfHeader() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: $"The {_csrfHeader} header is required.");
}
