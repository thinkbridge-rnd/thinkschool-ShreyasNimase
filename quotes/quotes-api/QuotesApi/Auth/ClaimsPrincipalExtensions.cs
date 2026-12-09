using System.Security.Claims;

namespace QuotesApi.Auth;

public static class ClaimsPrincipalExtensions
{
    // The caller's stable user id. Local tokens put it in "sub", Entra tokens in "oid".
    // Both handlers set MapInboundClaims = false, so these names arrive unchanged.
    // Returns null if neither claim is there (e.g. an anonymous user).
    public static string? GetUserId(this ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? user.FindFirst("oid")?.Value;
}
