using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Refresh token repository interface
/// </summary>
public interface IRefreshTokenRepository : IRepository<RefreshToken, Guid>
{
    /// <summary>Gets a refresh token record by its hashed or opaque token value.</summary>
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Atomically revokes an unexpired, currently active token. Returns false when another
    /// request already used/revoked it or it expired before the transition.
    /// </summary>
    Task<bool> TryRevokeAsync(
        Guid tokenId,
        string reason,
        string? replacedByToken = null,
        CancellationToken ct = default
    );

    /// <summary>Revokes all active refresh tokens belonging to a user.</summary>
    Task RevokeAllForCustomerAccountAsync(
        Guid customerAccountId,
        string? reason = null,
        CancellationToken ct = default
    );

    /// <summary>Revokes all active refresh tokens belonging to an operator.</summary>
    Task RevokeAllForUserAsync(
        Guid userId,
        string? reason = null,
        CancellationToken ct = default
    );

    /// <summary>Removes expired refresh token records.</summary>
    Task CleanupExpiredAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all active (non-revoked, non-expired) refresh tokens for a user
    /// </summary>
    Task<List<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Get all tracked active refresh tokens for a user ordered oldest-first for transactional pruning.
    /// </summary>
    Task<List<RefreshToken>> GetActiveTrackedByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all active (non-revoked, non-expired) refresh tokens for an end-user.
    /// </summary>
    Task<List<RefreshToken>> GetActiveByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all tracked active refresh tokens for an end-user ordered oldest-first for transactional pruning.
    /// </summary>
    Task<List<RefreshToken>> GetActiveTrackedByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Revoke all tokens for a user except the specified one
    /// </summary>
    Task RevokeAllExceptAsync(
        Guid userId,
        string exceptToken,
        string reason,
        CancellationToken ct = default
    );

    /// <summary>
    /// Revokes all active refresh tokens for an end-user except the specified token.
    /// </summary>
    Task RevokeAllExceptForCustomerAccountAsync(
        Guid customerAccountId,
        string exceptToken,
        string reason,
        CancellationToken ct = default
    );
}
