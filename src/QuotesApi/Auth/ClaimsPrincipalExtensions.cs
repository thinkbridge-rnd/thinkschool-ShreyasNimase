using System.Security.Claims;

namespace QuotesApi.Auth;

public static class ClaimsPrincipalExtensions
{
    // Identity added by us, so a claim of the same name inside a token is never trusted.
    public const string AppUserIdentity = "AppUser";
    public const string AppUserIdClaim = "app_user_id";

    extension(ClaimsPrincipal user)
    {
        // Entra tokens carry "oid" and map to our user; local tokens carry our id in "sub".
        public Guid? UserId
        {
            get
            {
                var raw = user.FindFirst("oid") is null
                    ? user.FindFirst("sub")?.Value
                    : user.Identities.FirstOrDefault(i => i.AuthenticationType == AppUserIdentity)
                        ?.FindFirst(AppUserIdClaim)?.Value;

                return Guid.TryParse(raw, out var id) ? id : null;
            }
        }
    }
}
