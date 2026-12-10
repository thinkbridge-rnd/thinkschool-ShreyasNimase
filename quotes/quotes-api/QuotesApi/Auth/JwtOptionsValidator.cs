using Microsoft.Extensions.Options;

namespace QuotesApi.Auth;

// The "Jwt" section rules as a class, so unit tests can call Validate directly.
// Registered as IValidateOptions<JwtOptions>; ValidateOnStart still runs it when the app boots.
public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Issuer))
            failures.Add("Jwt:Issuer is required.");
        if (string.IsNullOrWhiteSpace(options.Audience))
            failures.Add("Jwt:Audience is required.");
        if (options.AccessTokenLifetime <= TimeSpan.Zero)
            failures.Add("Jwt:AccessTokenLifetime must be positive.");
        if (options.RefreshTokenLifetime <= TimeSpan.Zero)
            failures.Add("Jwt:RefreshTokenLifetime must be positive.");
        // A refresh token that dies before the access token it renews is useless. This also catches
        // the classic TimeSpan typo: "15" binds as 15 DAYS, not minutes.
        else if (options.AccessTokenLifetime >= options.RefreshTokenLifetime)
            failures.Add("Jwt:AccessTokenLifetime must be shorter than Jwt:RefreshTokenLifetime.");

        // GetKeyBytes holds the key rules (present, base64, 32+ bytes). Keep its message.
        try
        {
            options.GetKeyBytes();
        }
        catch (InvalidOperationException ex)
        {
            failures.Add(ex.Message);
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
