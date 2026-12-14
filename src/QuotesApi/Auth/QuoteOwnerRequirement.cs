using Microsoft.AspNetCore.Authorization;

namespace QuotesApi.Auth;

// The rule "the caller must own the quote in the route". Just a marker: it holds no logic.
// QuoteOwnerHandler decides whether it is met.
public sealed class QuoteOwnerRequirement : IAuthorizationRequirement
{
}
