using System.Text.Json.Serialization;

namespace QuotesApi.Dtos;

public record LoginRequest(string? Email, string? Password);

// Names follow the OAuth 2 token response (RFC 6749 §5.1): snake_case, expires_in in seconds.
public record LoginResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);
