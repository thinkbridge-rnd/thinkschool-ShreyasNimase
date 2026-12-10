namespace QuotesApi.Auth;

// A record: options are a value, so two instances with the same settings are equal.
// The binder fills init-only properties and parses TimeSpan from "hh:mm:ss" / "d.hh:mm:ss".
public sealed record JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinKeyBytes = 32;   // 256 bits, required for HS256

    public string Issuer { get; init; } = "";
    public string Audience { get; init; } = "";
    public string Key { get; init; } = "";   // base64, comes from user-secrets / env vars, never appsettings
    public TimeSpan AccessTokenLifetime { get; init; } = TimeSpan.FromMinutes(15);
    public TimeSpan RefreshTokenLifetime { get; init; } = TimeSpan.FromDays(7);

    public byte[] GetKeyBytes()
    {
        if (string.IsNullOrWhiteSpace(Key))
            throw new InvalidOperationException("Jwt:Key is not configured. Set it with dotnet user-secrets.");

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(Key);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:Key must be a base64 string.");
        }

        if (bytes.Length < MinKeyBytes)
            throw new InvalidOperationException(
                $"Jwt:Key must be at least {MinKeyBytes} bytes (256 bits); got {bytes.Length}.");

        return bytes;
    }
}
