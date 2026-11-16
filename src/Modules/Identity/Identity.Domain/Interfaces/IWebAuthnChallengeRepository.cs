using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling web authn challenge repository actions.
/// </summary>
public interface IWebAuthnChallengeRepository : IRepository<WebAuthnChallenge, Guid>
{
    /// <summary>
    /// Get a valid (not expired, not used) challenge for an admin and ceremony type.
    /// </summary>
    Task<WebAuthnChallenge?> GetValidChallengeAsync(
        Guid? adminId,
        string ceremonyType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a valid challenge by the exact challenge string.
    /// </summary>
    Task<WebAuthnChallenge?> GetByChallengeAsync(
        string challengeBase64,
        string ceremonyType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Mark a challenge as used (single-use enforcement).
    /// </summary>
    Task MarkAsUsedAsync(Guid challengeId, CancellationToken ct = default);

    /// <summary>
    /// Delete all expired challenges (cleanup).
    /// </summary>
    Task<int> DeleteExpiredAsync(CancellationToken ct = default);

    /// <summary>
    /// Atomically claims and returns a valid, unused, unexpired challenge matching the supplied
    /// ceremony context, preventing concurrent replay attacks.
    /// </summary>
    Task<WebAuthnChallenge?> ConsumeAtomicallyAsync(
        string challengeBase64,
        string ceremonyType,
        Guid? adminId,
        string? origin,
        string? challengeToken = null,
        CancellationToken ct = default
    );
}
