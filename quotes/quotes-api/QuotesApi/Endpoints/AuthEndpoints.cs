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
        var group = app.MapGroup("/api/auth");

        group.MapPost("/login", async (LoginRequest request, QuoteDbContext db,
            ITokenService tokens, CancellationToken ct) =>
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

            var t = tokens.CreateTokens(user);
            return Results.Ok(new LoginResponse(t.AccessToken, t.RefreshToken, t.ExpiresIn));
        });

        return app;
    }
}
