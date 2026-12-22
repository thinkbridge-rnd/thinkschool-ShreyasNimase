using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Auth;

// Runs after a token is validated: finds or creates the user for an Entra "oid".
public sealed class EntraUserClaimsTransformation(IUserRepository users, IClock clock,
    IHttpContextAccessor http) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirst("oid")?.Value, out var objectId) || principal.UserId is not null)
            return principal;

        var ct = http.HttpContext?.RequestAborted ?? CancellationToken.None;
        var user = await users.FindByEntraObjectIdAsync(objectId, ct)
            ?? await users.GetOrAddEntraUserAsync(
                User.CreateFromEntra(objectId, principal.FindFirst("name")?.Value, clock.UtcNow), ct);

        // No claim for a disabled user, so every policy that needs a user id refuses them.
        if (!user.IsActive)
            return principal;

        var result = principal.Clone();
        result.AddIdentity(new ClaimsIdentity(
            [new Claim(ClaimsPrincipalExtensions.AppUserIdClaim, user.Id.ToString())],
            ClaimsPrincipalExtensions.AppUserIdentity));
        return result;
    }
}
