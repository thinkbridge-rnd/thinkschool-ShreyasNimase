using Microsoft.AspNetCore.Authorization;

namespace QuotesApi.Auth;

// The rule "the caller must own the collection in the route". Just a marker: it holds no logic.
// CollectionOwnerHandler decides whether it is met.
public sealed class CollectionOwnerRequirement : IAuthorizationRequirement
{
}
