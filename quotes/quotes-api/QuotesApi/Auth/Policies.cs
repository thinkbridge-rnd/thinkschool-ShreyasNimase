namespace QuotesApi.Auth;

// Names of the authorization policies and token scopes.
// Endpoints refer to these constants, never to raw strings.
public static class Policies
{
    // Policy names: what an endpoint asks for in .RequireAuthorization(...)
    public const string CanWriteQuotes = "can-write-quotes";
    public const string CanDeleteOwnQuote = "can-delete-own-quote";
    public const string CanEditOwnCollection = "can-edit-own-collection";
    public const string CanReadOwnCollection = "can-read-own-collection";

    // Scope values: what a token carries in its "scope" (local) or "scp" (Entra) claim
    public const string ScopeRead = "quotes.read";
    public const string ScopeWrite = "quotes.write";
}
