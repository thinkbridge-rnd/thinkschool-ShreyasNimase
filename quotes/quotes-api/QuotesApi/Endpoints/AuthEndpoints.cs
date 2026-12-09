using Microsoft.EntityFrameworkCore;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Models;

namespace QuotesApi.Endpoints;

public static class AuthEndpoints
{
    // Verified against when the email is unknown, so "no such user" takes as long as
    // "wrong password" and response time doesn't reveal which emails exist.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("dummy-password-for-timing");

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // Public: login/refresh/logout can't require the token they're trying to get.
        var group = app.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/login", async (LoginRequest request, QuoteDbContext db,
            IRefreshTokenService refreshTokens, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(request.Email)) errors["email"] = ["email is required."];
            if (string.IsNullOrEmpty(request.Password)) errors["password"] = ["password is required."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var email = User.NormalizeEmail(request.Email);
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

            if (user is null)
            {
                BCrypt.Net.BCrypt.Verify(request.Password, DummyHash);   // burn the same time
                return Results.Unauthorized();
            }

            if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
                return Results.Unauthorized();

            // Every login starts a new token family (phone and laptop = two independent chains).
            var t = await refreshTokens.IssueAsync(user, Guid.NewGuid(), ct);
            return Results.Ok(new LoginResponse(t.AccessToken, t.RefreshToken, t.ExpiresIn));
        });

        group.MapPost("/refresh", async (RefreshRequest request,
            IRefreshTokenService refreshTokens, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
                return MissingRefreshToken();

            var result = await refreshTokens.RotateAsync(request.RefreshToken, ct);

            // Invalid and ReuseDetected both give a plain 401: never tell the caller WHY it failed.
            // Reuse is already logged as a security event inside the service.
            return result.Status == RefreshStatus.Success
                ? Results.Ok(new LoginResponse(result.Tokens!.AccessToken, result.Tokens.RefreshToken, result.Tokens.ExpiresIn))
                : Results.Unauthorized();
        });

        group.MapPost("/logout", async (RefreshRequest request,
            IRefreshTokenService refreshTokens, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
                return MissingRefreshToken();

            // 204 even for unknown tokens: idempotent, and it doesn't reveal which tokens exist.
            await refreshTokens.RevokeAsync(request.RefreshToken, ct);
            return Results.NoContent();
        });

        return app;
    }

    private static IResult MissingRefreshToken() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["refresh_token"] = ["refresh_token is required."],
        });
}
