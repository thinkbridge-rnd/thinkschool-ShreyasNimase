namespace QuotesApi.Auth;

public static class Policies
{
    public const string CanWriteQuotes = "can-write-quotes";
    public const string CanDeleteOwnQuote = "can-delete-own-quote";
    public const string CanEditOwnCollection = "can-edit-own-collection";
    public const string CanReadOwnCollection = "can-read-own-collection";
    public const string CanListOwnCollections = "can-list-own-collections";

    public const string ScopeRead = "quotes.read";
    public const string ScopeWrite = "quotes.write";
}
