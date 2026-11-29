using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// ScopeGrant repository interface.
/// Handles ad-hoc, auditable, time-bound access-scope overrides for admins.
/// </summary>
public interface IScopeGrantRepository : IRepository<ScopeGrant, Guid>
{
    /// <summary>
    /// Get the active (non-revoked, non-expired) grant for an admin+permission pair, if any.
    /// Consulted by IDataScopeService as the highest-priority scope source.
    /// </summary>
    Task<ScopeGrant?> GetActiveGrantAsync(
        Guid adminId,
        Guid permissionId,
        CancellationToken ct = default
    );

    /// <summary>Gets all active scope grants for an administrator.</summary>
    Task<IReadOnlyList<ScopeGrant>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    );
}
