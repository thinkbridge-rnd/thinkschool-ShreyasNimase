using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Auth;

public sealed class CollectionOwnerHandler(ICollectionRepository collections) : AuthorizationHandler<CollectionOwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, CollectionOwnerRequirement requirement)
    {
        // Fail closed: any early return without Succeed means 403.
        if (context.Resource is not HttpContext http)
            return;

        if (!int.TryParse(http.GetRouteValue("id")?.ToString(), out var id))
            return;

        var collection = await collections.GetByIdAsync(id, http.RequestAborted);

        // Missing collection: let it through so the endpoint answers 404, not a misleading 403.
        if (collection is null)
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.UserId;
        if (userId is not null && collection.OwnerId == userId)
            context.Succeed(requirement);
    }
}
