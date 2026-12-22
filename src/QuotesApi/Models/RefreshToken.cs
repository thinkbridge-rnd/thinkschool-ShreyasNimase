namespace QuotesApi.Models;

// Only the SHA-256 hash is stored, so a database leak gives no usable tokens.
public sealed class RefreshToken
{
    private RefreshToken() { }

    public int Id { get; private set; }
    public string TokenHash { get; private set; } = "";
    public Guid UserId { get; private set; }

    // Shared by every token from one login, so reuse can revoke the whole chain.
    public Guid FamilyId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    // Revoked and replaced means already used for a refresh; seeing it again is reuse.
    public bool WasRotated => ReplacedByTokenHash is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public static RefreshToken Create(string? tokenHash, Guid userId, Guid familyId,
        DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new DomainException("Token hash is required.");
        if (userId == Guid.Empty)
            throw new DomainException("UserId is required.");
        if (familyId == Guid.Empty)
            throw new DomainException("FamilyId is required.");
        if (expiresAt <= createdAt)
            throw new DomainException("ExpiresAt must be after CreatedAt.");

        return new RefreshToken
        {
            TokenHash = tokenHash,
            UserId = userId,
            FamilyId = familyId,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    // Revoking twice keeps the first timestamp.
    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    public void MarkReplaced(DateTimeOffset now, string replacedByTokenHash)
    {
        if (IsRevoked)
            throw new DomainException("A revoked refresh token cannot be rotated.");
        if (string.IsNullOrWhiteSpace(replacedByTokenHash))
            throw new DomainException("Replacement token hash is required.");

        RevokedAt = now;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
