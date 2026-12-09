namespace QuotesApi.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinKeyBytes = 32;   // 256 bits, required for HS256

    public string Issuer { get; init; } = "";
    public string Audience { get; init; } = "";
    public string Key { get; init; } = "";   // base64, comes from user-secrets / env vars, never appsettings
    public int AccessTokenMinutes { get; init; } = 15;
    public int RefreshTokenDays { get; init; } = 7;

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
