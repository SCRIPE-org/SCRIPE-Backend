using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// ScopeGrant repository interface.
/// Handles ad-hoc, auditable, time-bound access-scope overrides for users.
/// </summary>
public interface IScopeGrantRepository : IRepository<ScopeGrant, Guid>
{
    /// <summary>
    /// Get the active (non-revoked, non-expired) grant for a user+permission pair, if any.
    /// Consulted by IDataScopeService as the highest-priority scope source.
    /// </summary>
    Task<ScopeGrant?> GetActiveGrantAsync(
        Guid userId,
        Guid permissionId,
        CancellationToken ct = default
    );

    /// <summary>Gets all active scope grants for an operator.</summary>
    Task<IReadOnlyList<ScopeGrant>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    );
}
