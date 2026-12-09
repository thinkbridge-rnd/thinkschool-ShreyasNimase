using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Auth;

// Decides CollectionOwnerRequirement. Same shape as QuoteOwnerHandler: resolved from DI
// (registered scoped in AuthExtensions) so it can use the repository.
public sealed class CollectionOwnerHandler : AuthorizationHandler<CollectionOwnerRequirement>
{
    private readonly ICollectionRepository _collections;

    public CollectionOwnerHandler(ICollectionRepository collections)
    {
        _collections = collections;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, CollectionOwnerRequirement requirement)
    {
        // Fail closed: every early "return" without Succeed means the policy fails -> 403.

        // For endpoint policies (.RequireAuthorization("...")), the resource is the HttpContext.
        if (context.Resource is not HttpContext http)
            return;

        if (!int.TryParse(http.GetRouteValue("id")?.ToString(), out var id))
            return;

        var collection = await _collections.GetByIdAsync(id, http.RequestAborted);

        // Missing collection: let it through so the endpoint answers 404.
        // Saying 403 here would wrongly suggest it exists but belongs to someone else.
        if (collection is null)
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.GetUserId();
        if (userId is not null && collection.OwnerId == userId)
            context.Succeed(requirement);
    }
}
