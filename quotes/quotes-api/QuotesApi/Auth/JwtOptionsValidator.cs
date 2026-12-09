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
        if (options.AccessTokenMinutes <= 0)
            failures.Add("Jwt:AccessTokenMinutes must be positive.");
        if (options.RefreshTokenDays <= 0)
            failures.Add("Jwt:RefreshTokenDays must be positive.");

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
