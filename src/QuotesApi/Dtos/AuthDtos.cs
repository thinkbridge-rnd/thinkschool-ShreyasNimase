using System.Text.Json.Serialization;

namespace QuotesApi.Dtos;

public record LoginRequest(string? Email, string? Password);

public record LoginResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);
