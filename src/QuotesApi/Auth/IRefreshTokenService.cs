namespace QuotesApi.Auth;

public enum RefreshStatus
{
    Success,
    Invalid,
    ReuseDetected,
}

public sealed record RefreshResult(RefreshStatus Status, TokenPair? Tokens = null)
{
    public static readonly RefreshResult Invalid = new(RefreshStatus.Invalid);
    public static readonly RefreshResult ReuseDetected = new(RefreshStatus.ReuseDetected);
    public static RefreshResult Success(TokenPair tokens) => new(RefreshStatus.Success, tokens);
}

public interface IRefreshTokenService
{
    /// <summary>Login passes a new FamilyId; rotation passes the old token's FamilyId.</summary>
    Task<TokenPair> IssueAsync(Models.User user, Guid familyId, CancellationToken ct);

    Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct);

    /// <summary>Unknown tokens are ignored.</summary>
    Task RevokeAsync(string rawToken, CancellationToken ct);
}
