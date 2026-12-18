namespace QuotesApi.Auth;

public static class AuthSchemes
{
    public const string Local = "LocalJwt";
    public const string Entra = "Entra";
    public const string Selector = "LocalOrEntra";
}
