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

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/login", async (LoginRequest request, IUserRepository users,
            IRefreshTokenService refreshTokens, IClock clock, CancellationToken ct) =>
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
            return Results.Ok(new LoginResponse(t.AccessToken, t.RefreshToken, t.ExpiresIn));
        });

        group.MapPost("/refresh", async (RefreshRequest request,
            IRefreshTokenService refreshTokens, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
                return MissingRefreshToken();

            var result = await refreshTokens.RotateAsync(request.RefreshToken, ct);

            // Invalid and ReuseDetected both give a plain 401: never tell the caller why.
            return result.Status == RefreshStatus.Success
                ? Results.Ok(new LoginResponse(result.Tokens!.AccessToken, result.Tokens.RefreshToken, result.Tokens.ExpiresIn))
                : Results.Unauthorized();
        });

        group.MapPost("/logout", async (RefreshRequest request,
            IRefreshTokenService refreshTokens, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
                return MissingRefreshToken();

            // 204 even for unknown tokens so it doesn't reveal which tokens exist.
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
