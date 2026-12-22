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

public sealed class RefreshTokenService(QuoteDbContext db, ITokenService tokens, IClock clock,
    IOptionsSnapshot<JwtOptions> options, ILogger<RefreshTokenService> logger) : IRefreshTokenService
{
    private readonly TimeSpan _lifetime = options.Value.RefreshTokenLifetime;

    public async Task<TokenPair> IssueAsync(User user, Guid familyId, CancellationToken ct)
    {
        var (pair, row) = CreatePair(user, familyId, clock.UtcNow);
        db.RefreshTokens.Add(row);
        await db.SaveChangesAsync(ct);
        return pair;
    }

    public async Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct)
    {
        // Never tag the raw token or the email.
        using var activity = TelemetryExtensions.Source.StartActivity("refresh-token.rotate");
        var result = await RotateCoreAsync(rawToken, activity, ct);
        activity?.SetTag("rotate.outcome", result.Status.ToString());
        return result;
    }

    private async Task<RefreshResult> RotateCoreAsync(string rawToken, Activity? activity, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var hash = Hash(rawToken);

        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null)
            return RefreshResult.Invalid;

        activity?.SetTag("user.id", token.UserId.ToString());
        activity?.SetTag("token.family_id", token.FamilyId.ToString());

        // Already rotated means two parties hold it (user + thief): revoke the whole family.
        if (token.WasRotated)
            return await HandleReuseAsync(token, activity, now, ct);

        // Checked in C#, not SQL: SQLite can't compare DateTimeOffset.
        if (!token.IsActive(now))
            return RefreshResult.Invalid;

        var user = await db.Users.FindAsync([token.UserId], ct);
        if (user is not { IsActive: true })
            return RefreshResult.Invalid;

        var (pair, newRow) = CreatePair(user, token.FamilyId, now);
        token.MarkReplaced(now, newRow.TokenHash);
        db.RefreshTokens.Add(newRow);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request used this token first, which is reuse too.
            return await HandleReuseAsync(token, activity, now, ct);
        }

        return RefreshResult.Success(pair);
    }

    public async Task RevokeAsync(string rawToken, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var hash = Hash(rawToken);

        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || !token.IsActive(now))
            return;

        token.Revoke(now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A refresh won the race, so revoke what it issued too.
            await RevokeFamilyAsync(token.FamilyId, now, ct);
        }
    }

    // A fast hash is safe here: the token is 64 random bytes, not a guessable password.
    public static string Hash(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private (TokenPair Pair, RefreshToken Row) CreatePair(User user, Guid familyId, DateTimeOffset now)
    {
        var pair = tokens.CreateTokens(user);
        var row = RefreshToken.Create(Hash(pair.RefreshToken), user.Id, familyId, now, now + _lifetime);
        return (pair, row);
    }

    private async Task<RefreshResult> HandleReuseAsync(RefreshToken token, Activity? activity,
        DateTimeOffset now, CancellationToken ct)
    {
        activity?.AddEvent(new ActivityEvent("token.reuse_detected"));
        activity?.SetStatus(ActivityStatusCode.Error, "refresh token reuse detected");
        await RevokeFamilyAsync(token.FamilyId, now, ct);
        logger.LogWarning(
            "SECURITY: refresh token reuse detected for user {UserId}, family {FamilyId}. Whole family revoked.",
            token.UserId, token.FamilyId);
        return RefreshResult.ReuseDetected;
    }

    // One set-based update, so concurrent revocations can't conflict with each other.
    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct)
    {
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

        // The bulk update bypasses tracked entities, so drop the stale copies.
        db.ChangeTracker.Clear();
    }
}
