using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository abstraction for atomic persistence, throttling, and consumption of <see cref="PasswordResetToken"/> rows.
/// </summary>
public interface IPasswordResetTokenRepository
{
    /// <summary>Adds a new <see cref="PasswordResetToken"/> to the current DbContext unit of work.</summary>
    Task AddAsync(PasswordResetToken token, CancellationToken ct = default);

    /// <summary>
    /// Finds a non-deleted token matching <paramref name="tokenHash"/> and <paramref name="purpose"/>.
    /// </summary>
    Task<PasswordResetToken?> FindByTokenHashAsync(
        string tokenHash,
        string purpose,
        CancellationToken ct = default
    );

    /// <summary>
    /// Finds the most recent valid token matching <paramref name="normalizedEmail"/>,
    /// <paramref name="tokenHash"/>, and <paramref name="purpose"/>.
    /// </summary>
    Task<PasswordResetToken?> FindByEmailAndTokenHashAsync(
        string normalizedEmail,
        string tokenHash,
        string purpose,
        CancellationToken ct = default
    );

    /// <summary>
    /// Counts tokens created since <paramref name="sinceUtc"/> for the specified email and purpose,
    /// optionally scoped to a specific tenant.
    /// </summary>
    Task<int> CountRecentByEmailAsync(
        string normalizedEmail,
        string purpose,
        DateTime sinceUtc,
        Guid? scopedTenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically increments <see cref="PasswordResetToken.FailedAttempts"/> when the token has not
    /// already hit <see cref="PasswordResetToken.MaxVerificationAttempts"/> or been consumed.
    /// Returns false if the token is missing, consumed, or already locked out.
    /// </summary>
    Task<bool> TryIncrementFailedAttemptsAsync(
        Guid tokenId,
        int maxAttempts = PasswordResetToken.MaxVerificationAttempts,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically marks a valid unconsumed token as consumed via SQL <c>ExecuteUpdateAsync</c>.
    /// Returns true strictly when exactly 1 row was transitioned from unconsumed to consumed.
    /// </summary>
    Task<bool> TryConsumeAsync(Guid tokenId, DateTime utcNow, CancellationToken ct = default);

    /// <summary>
    /// Invalidates any active unconsumed tokens for <paramref name="normalizedEmail"/> and
    /// <paramref name="purpose"/> once recovery succeeds.
    /// </summary>
    Task InvalidateActiveByEmailAsync(
        string normalizedEmail,
        string purpose,
        DateTime utcNow,
        Guid? scopedTenantId = null,
        CancellationToken ct = default
    );
}
