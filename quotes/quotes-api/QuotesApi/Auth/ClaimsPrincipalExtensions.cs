using System.Security.Claims;

namespace QuotesApi.Auth;

public static class ClaimsPrincipalExtensions
{
    // C# 14 extension block: everything inside extends ClaimsPrincipal, and `user` is the receiver.
    // Before C# 14 only extension METHODS existed (`this ClaimsPrincipal user`); a block can also
    // declare extension PROPERTIES, so callers write `user.UserId` like a real property.
    extension(ClaimsPrincipal user)
    {
        // The caller's stable user id. Local tokens put it in "sub", Entra tokens in "oid".
        // Both handlers set MapInboundClaims = false, so these names arrive unchanged.
        // Null if neither claim is there (e.g. an anonymous user).
        public string? UserId => user.FindFirst("sub")?.Value ?? user.FindFirst("oid")?.Value;
    }
}
