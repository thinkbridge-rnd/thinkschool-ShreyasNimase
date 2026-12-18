using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Auth;

public sealed class QuoteOwnerHandler(IQuoteRepository quotes) : AuthorizationHandler<QuoteOwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, QuoteOwnerRequirement requirement)
    {
        // Fail closed: any early return without Succeed means 403.
        if (context.Resource is not HttpContext http)
            return;

        if (!int.TryParse(http.GetRouteValue("id")?.ToString(), out var id))
            return;

        var quote = await quotes.GetByIdAsync(id, http.RequestAborted);

        // Missing or soft-deleted quote: let it through so the endpoint answers 404, not a misleading 403.
        if (quote is null)
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.UserId;
        if (userId is not null && quote.OwnerId == userId)
            context.Succeed(requirement);
    }
}
