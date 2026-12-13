namespace QuotesApi.Models;

// One row per refresh token. The raw token is only ever held by the client;
// the server keeps its SHA-256 hash, so a database leak gives no usable tokens.
public sealed class RefreshToken
{
    private RefreshToken() { }   // used by EF Core

    public int Id { get; private set; }
    public string TokenHash { get; private set; } = "";
    public int UserId { get; private set; }

    // Every token from one login shares a FamilyId, so reuse can revoke the whole chain in one query.
    public Guid FamilyId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }        // null = not revoked
    public string? ReplacedByTokenHash { get; private set; }      // set when rotated; never the raw token

    public bool IsRevoked => RevokedAt is not null;

    // Revoked AND replaced means it was already used for a refresh. Seeing it again = reuse.
    public bool WasRotated => ReplacedByTokenHash is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public static RefreshToken Create(string? tokenHash, int userId, Guid familyId,
        DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new DomainException("Token hash is required.");
        if (userId <= 0)
            throw new DomainException("UserId must be positive.");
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

    // Logout or chain revocation: no replacement. Revoking twice keeps the first timestamp.
    public void Revoke(DateTimeOffset now)
    {
        RevokedAt ??= now;
    }

    // Rotation: this token is used up and points at the one that replaced it.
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
