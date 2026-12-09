using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Auth;

// Decides QuoteOwnerRequirement. Resolved from DI (registered scoped in AuthExtensions),
// so it can take services in its constructor like any other class.
public sealed class QuoteOwnerHandler : AuthorizationHandler<QuoteOwnerRequirement>
{
    private readonly IQuoteRepository _quotes;

    public QuoteOwnerHandler(IQuoteRepository quotes)
    {
        _quotes = quotes;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, QuoteOwnerRequirement requirement)
    {
        // Fail closed: every early "return" without Succeed means the policy fails -> 403.

        // For endpoint policies (.RequireAuthorization("...")), the resource is the HttpContext.
        if (context.Resource is not HttpContext http)
            return;

        if (!int.TryParse(http.GetRouteValue("id")?.ToString(), out var id))
            return;

        var quote = await _quotes.GetByIdAsync(id, http.RequestAborted);

        // Missing (or soft-deleted) quote: let it through so the endpoint answers 404.
        // Saying 403 here would wrongly suggest the quote exists but belongs to someone else.
        if (quote is null)
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.GetUserId();
        if (userId is not null && quote.OwnerId == userId)
            context.Succeed(requirement);
    }
}
