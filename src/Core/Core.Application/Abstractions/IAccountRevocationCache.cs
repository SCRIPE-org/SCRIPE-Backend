namespace Core.Application.Abstractions;

/// <summary>
/// Tracks the most recent "sign everyone out" moment for a user or customer account, so an
/// already-issued access token can be rejected before its natural expiry.
///
/// Access tokens carry no per-device/per-session identifier (they're intentionally lean — see
/// <c>JwtService</c>), so revoking one device or one session can't invalidate that one token
/// specifically. Instead, any revocation marks the WHOLE account: every token issued before the
/// mark stops being accepted on its very next request, even though it hasn't naturally expired
/// yet. Tokens issued AFTER the mark (i.e. from a fresh login) are unaffected.
/// </summary>
public interface IAccountRevocationCache
{
    /// <summary>
    /// Record that everything issued to this account before now must be rejected, and return
    /// the exact UTC cutoff persisted by the cache so callers rotating a surviving session
    /// can stamp replacement tokens deterministically after that cutoff.
    /// Call this whenever a device, session, or refresh token is revoked out from under an
    /// otherwise-still-valid access token.
    /// </summary>
    Task<DateTimeOffset> MarkRevokedAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Record a specific UTC cutoff, used when a durable revocation timestamp must be retried
    /// without advancing the cutoff past tokens issued after that revocation.
    /// </summary>
    Task MarkRevokedAtAsync(Guid accountId, DateTime revokedAtUtc, CancellationToken ct = default);

    /// <summary>
    /// True if <paramref name="accountId"/> has been marked revoked at or after
    /// <paramref name="tokenIssuedAtUtc"/> — i.e. the token predates the revocation and must be
    /// rejected. False (including "never marked" and "cache entry expired") means proceed as
    /// normal; this is a fast-reject optimization, not the source of truth for account state.
    /// </summary>
    Task<bool> IsTokenRevokedAsync(
        Guid accountId,
        DateTime tokenIssuedAtUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Marks a single JWT token identifier (<c>jti</c>) as revoked for the remaining
    /// <paramref name="lifetime"/> without invalidating other active devices/sessions
    /// belonging to the same account (used by single-device logout).
    /// </summary>
    Task MarkJtiRevokedAsync(string jti, TimeSpan lifetime, CancellationToken ct = default);

    /// <summary>
    /// Returns true if the supplied JWT token identifier (<c>jti</c>) was explicitly revoked
    /// (for example via single-device logout).
    /// </summary>
    Task<bool> IsJtiRevokedAsync(string jti, CancellationToken ct = default);

    /// <summary>
    /// Associates a <see cref="Guid"/> refresh-token session identifier with its currently active
    /// JWT <c>jti</c> claim so single-session revocation can invalidate only that session's access token.
    /// </summary>
    Task BindSessionJtiAsync(
        Guid refreshTokenId,
        string jti,
        TimeSpan lifetime,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves the most recently bound JWT <c>jti</c> claim for a refresh-token session, if tracked.
    /// </summary>
    Task<string?> GetSessionJtiAsync(Guid refreshTokenId, CancellationToken ct = default);
}
