using QuotesApi.Models;

namespace QuotesApi.Auth;

public sealed record TokenPair(string AccessToken, string RefreshToken, int ExpiresIn);

public interface ITokenService
{
    TokenPair CreateTokens(User user);
}
