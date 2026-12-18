namespace QuotesApi.Auth;

public sealed class EntraOptions
{
    public const string SectionName = "Entra";

    // Public identifiers, not secrets, so appsettings.json is fine.
    public string TenantId { get; init; } = "";
    public string ClientId { get; init; } = "";

    public string Authority => $"https://login.microsoftonline.com/{TenantId}/v2.0";

    // For v2 access tokens, "iss" is exactly the authority URL.
    public string Issuer => Authority;
}
