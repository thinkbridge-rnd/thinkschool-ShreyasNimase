using System.Security.Claims;

namespace QuotesApi.Auth;

public static class ClaimsPrincipalExtensions
{
    extension(ClaimsPrincipal user)
    {
        // Local tokens carry the id in "sub", Entra tokens in "oid".
        public string? UserId => user.FindFirst("sub")?.Value ?? user.FindFirst("oid")?.Value;
    }
}
