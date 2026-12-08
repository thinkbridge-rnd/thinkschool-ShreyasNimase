namespace QuotesApi.Models;

public sealed class User
{
    public const int MaxEmailLength = 256;

    private User() { }   // used by EF Core

    public int Id { get; private set; }
    public string Email { get; private set; } = "";          // always stored trimmed + lower-case
    public string PasswordHash { get; private set; } = "";   // BCrypt hash, never the plain password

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

    // Login must look users up with the same rule, so it lives here in one place.
    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";
}
