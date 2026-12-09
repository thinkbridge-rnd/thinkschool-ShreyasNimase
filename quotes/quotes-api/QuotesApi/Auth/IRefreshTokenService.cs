namespace QuotesApi.Auth;

public enum RefreshStatus
{
    Success,
    Invalid,         // unknown, expired, or revoked by logout
    ReuseDetected,   // an already-rotated token came back: the whole family was revoked
}

// Tokens is set only when Status is Success.
public sealed record RefreshResult(RefreshStatus Status, TokenPair? Tokens = null)
{
    public static readonly RefreshResult Invalid = new(RefreshStatus.Invalid);
    public static readonly RefreshResult ReuseDetected = new(RefreshStatus.ReuseDetected);
    public static RefreshResult Success(TokenPair tokens) => new(RefreshStatus.Success, tokens);
}

public interface IRefreshTokenService
{
    // Mints an access + refresh pair and stores the refresh token's hash.
    // Login passes a new FamilyId; rotation passes the old token's FamilyId.
    Task<TokenPair> IssueAsync(Models.User user, Guid familyId, CancellationToken ct);

    // Validates the refresh token, burns it, and returns a new pair in the same family.
    Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct);

    // Logout: revokes the token if it is still active. Unknown tokens are ignored.
    Task RevokeAsync(string rawToken, CancellationToken ct);
}
