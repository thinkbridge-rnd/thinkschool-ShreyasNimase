namespace QuotesApi.Models;

public sealed class User
{
    public const int MaxEmailLength = 256;
    public const int MaxDisplayNameLength = 100;
    public const int MaxPasswordHashLength = 100;

    private User() { }

    public Guid Id { get; private set; }
    public string? Email { get; private set; }
    public string? PasswordHash { get; private set; }
    public Guid? EntraObjectId { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }

    // Password logins only: Entra sends a token per request, not a login.
    public DateTimeOffset? LastLoginAt { get; private set; }

    public static User Create(string? email, string? passwordHash, DateTimeOffset createdAt)
    {
        var normalized = NormalizeEmail(email);

        if (normalized.Length < 1 || normalized.Length > MaxEmailLength)
            throw new DomainException($"Email must be 1 to {MaxEmailLength} characters.");
        if (!normalized.Contains('@'))
            throw new DomainException("Email must contain '@'.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");

        return new User { Email = normalized, PasswordHash = passwordHash, CreatedAt = createdAt };
    }

    // No email on purpose: matching accounts by email would allow account takeover.
    public static User CreateFromEntra(Guid entraObjectId, string? displayName, DateTimeOffset createdAt)
    {
        if (entraObjectId == Guid.Empty)
            throw new DomainException("EntraObjectId is required.");

        var name = displayName?.Trim();
        if (name is { Length: > MaxDisplayNameLength })
            name = name[..MaxDisplayNameLength];

        return new User
        {
            EntraObjectId = entraObjectId,
            DisplayName = string.IsNullOrEmpty(name) ? null : name,
            CreatedAt = createdAt,
        };
    }

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;

    public void Deactivate() => IsActive = false;

    // Shared with login so lookups use the same rule as storage.
    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";
}
