using Microsoft.Extensions.Options;

namespace QuotesApi.Auth;

// The "Entra" section rules as a class, so unit tests can call Validate directly.
public sealed class EntraOptionsValidator : IValidateOptions<EntraOptions>
{
    public ValidateOptionsResult Validate(string? name, EntraOptions options)
    {
        var failures = new List<string>();

        if (!Guid.TryParse(options.TenantId, out _))
            failures.Add("Entra:TenantId must be a GUID.");
        if (!Guid.TryParse(options.ClientId, out _))
            failures.Add("Entra:ClientId must be a GUID.");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
