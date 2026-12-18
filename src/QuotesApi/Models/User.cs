namespace QuotesApi.Models;

public sealed class User
{
    public const int MaxEmailLength = 256;

    private User() { }

    public int Id { get; private set; }
    public string Email { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";

    public static User Create(string? email, string? passwordHash)
    {
        var normalized = NormalizeEmail(email);

        if (normalized.Length < 1 || normalized.Length > MaxEmailLength)
            throw new DomainException($"Email must be 1 to {MaxEmailLength} characters.");
        if (!normalized.Contains('@'))
            throw new DomainException("Email must contain '@'.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");

        return new User { Email = normalized, PasswordHash = passwordHash };
    }

    // Shared with login so lookups use the same rule as storage.
    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";
}
