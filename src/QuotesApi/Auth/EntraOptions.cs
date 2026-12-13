namespace QuotesApi.Auth;

public sealed class EntraOptions
{
    public const string SectionName = "Entra";

    // Public identifiers from the Entra app registration, not secrets, so appsettings.json is fine.
    public string TenantId { get; init; } = "";
    public string ClientId { get; init; } = "";

    // Where the JwtBearer handler finds Entra's OIDC metadata and public signing keys (JWKS).
    public string Authority => $"https://login.microsoftonline.com/{TenantId}/v2.0";

    // For v2 access tokens, "iss" is exactly the authority URL.
    // The policy scheme compares against this, and the Entra handler validates it.
    public string Issuer => Authority;
}
