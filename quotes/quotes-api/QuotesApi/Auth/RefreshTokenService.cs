using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QuotesApi.Data;
using QuotesApi.Extensions;
using QuotesApi.Models;
using QuotesApi.Time;

namespace QuotesApi.Auth;

// Scoped, because it uses QuoteDbContext (scoped). ITokenService is a singleton, which is fine to inject here.
public sealed class RefreshTokenService : IRefreshTokenService
{
    private readonly QuoteDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;
    private readonly ILogger<RefreshTokenService> _logger;
    private readonly TimeSpan _lifetime;

    // Scoped, so IOptionsSnapshot: computed once per request, so one request sees one
    // consistent value even if appsettings.json changes halfway through it.
    public RefreshTokenService(QuoteDbContext db, ITokenService tokens, IClock clock,
        IOptionsSnapshot<JwtOptions> options, ILogger<RefreshTokenService> logger)
    {
        _db = db;
        _tokens = tokens;
        _clock = clock;
        _logger = logger;
        _lifetime = options.Value.RefreshTokenLifetime;
    }

    public async Task<TokenPair> IssueAsync(User user, Guid familyId, CancellationToken ct)
    {
        var (pair, row) = CreatePair(user, familyId, _clock.UtcNow);
        _db.RefreshTokens.Add(row);
        await _db.SaveChangesAsync(ct);
        return pair;
    }

    public async Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct)
    {
        // Null when nobody listens, hence ?. everywhere. Never tag the raw token or the email.
        using var activity = TelemetryExtensions.Source.StartActivity("refresh-token.rotate");
        var result = await RotateCoreAsync(rawToken, activity, ct);
        activity?.SetTag("rotate.outcome", result.Status.ToString());
        return result;
    }

    private async Task<RefreshResult> RotateCoreAsync(string rawToken, Activity? activity, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var hash = Hash(rawToken);

        // 1. Does it exist? Look up by hash: we never stored the raw token.
        var token = await _db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null)
            return RefreshResult.Invalid;

        activity?.SetTag("user.id", token.UserId.ToString());
        activity?.SetTag("token.family_id", token.FamilyId.ToString());

        // 2. Already rotated? Then two parties hold it (user + thief). Kill the whole family.
        if (token.WasRotated)
        {
            activity?.AddEvent(new ActivityEvent("token.reuse_detected"));
            activity?.SetStatus(ActivityStatusCode.Error, "refresh token reuse detected");
            await RevokeFamilyAsync(token.FamilyId, now, ct);
            _logger.LogWarning(
                "SECURITY: refresh token reuse detected for user {UserId}, family {FamilyId}. Whole family revoked.",
                token.UserId, token.FamilyId);
            return RefreshResult.ReuseDetected;
        }

        // 3. Revoked by logout, or expired. Checked in C#, not SQL: SQLite can't compare DateTimeOffset.
        if (!token.IsActive(now))
            return RefreshResult.Invalid;

        var user = await _db.Users.FindAsync([token.UserId], ct);
        if (user is null)
            return RefreshResult.Invalid;

        // 4. Rotate: new pair in the SAME family, old one marked replaced. One SaveChanges = one transaction.
        var (pair, newRow) = CreatePair(user, token.FamilyId, now);
        token.MarkReplaced(now, newRow.TokenHash);
        _db.RefreshTokens.Add(newRow);
        await _db.SaveChangesAsync(ct);

        return RefreshResult.Success(pair);
    }

    public async Task RevokeAsync(string rawToken, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var hash = Hash(rawToken);

        var token = await _db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || !token.IsActive(now))
            return;   // nothing to do; logout stays idempotent

        token.Revoke(now);
        await _db.SaveChangesAsync(ct);
    }

    // SHA-256 is deterministic, so the same raw token always gives the same hash and we can look it up.
    // A fast hash is safe here because the token is 64 random bytes, not a guessable password.
    public static string Hash(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private (TokenPair Pair, RefreshToken Row) CreatePair(User user, Guid familyId, DateTimeOffset now)
    {
        var pair = _tokens.CreateTokens(user);   // access JWT + raw random refresh string
        var row = RefreshToken.Create(Hash(pair.RefreshToken), user.Id, familyId, now, now + _lifetime);
        return (pair, row);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct)
    {
        // "RevokedAt == null" is an IS NULL check, which SQLite handles fine.
        var active = await _db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var t in active)
            t.Revoke(now);

        await _db.SaveChangesAsync(ct);
    }
}
