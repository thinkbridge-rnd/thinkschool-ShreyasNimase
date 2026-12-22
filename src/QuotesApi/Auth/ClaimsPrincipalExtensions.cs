using System.Security.Claims;

namespace QuotesApi.Auth;

public static class ClaimsPrincipalExtensions
{
    extension(ClaimsPrincipal user)
    {
        // "oid" first: Entra tokens also carry "sub", which differs per app; local tokens have no "oid".
        public string? UserId => user.FindFirst("oid")?.Value ?? user.FindFirst("sub")?.Value;
    }
}
