using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for WebAuthn ceremony challenges.
/// </summary>
public interface IWebAuthnChallengeRepository : IRepository<WebAuthnChallenge, Guid>
{
    /// <summary>
    /// Get a valid (not expired, not used) challenge for an admin and ceremony type.
    /// </summary>
    Task<WebAuthnChallenge?> GetValidChallengeAsync(
        Guid? adminId,
        string ceremonyType,
        CancellationToken ct = default);

    /// <summary>
    /// Mark a challenge as used (single-use enforcement).
    /// </summary>
    Task MarkAsUsedAsync(Guid challengeId, CancellationToken ct = default);

    /// <summary>
    /// Delete all expired challenges (cleanup).
    /// </summary>
    Task<int> DeleteExpiredAsync(CancellationToken ct = default);
}
