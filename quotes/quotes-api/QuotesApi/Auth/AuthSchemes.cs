namespace QuotesApi.Auth;

// Names of the authentication schemes, kept in one place so a typo can't create a
// second, unconfigured scheme.
public static class AuthSchemes
{
    public const string Local = "LocalJwt";          // tokens this API signs itself (HS256)
    public const string Entra = "Entra";             // tokens Microsoft Entra ID signs (RS256)
    public const string Selector = "LocalOrEntra";   // policy scheme: picks one of the two by "iss"
}
