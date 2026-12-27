using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>Identity persistence abstraction for active, tenant-bound operational grants.</summary>
public interface IOperationalScopeGrantRepository : IRepository<OperationalScopeGrant, Guid>
{
    /// <summary>Gets active operational scope grants for an operator within a tenant.</summary>
    Task<IReadOnlyList<OperationalScopeGrant>> GetActiveForUserAndTenantAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks the exact tenant-context grant tuple. The implementation bypasses ambient tenant
    /// filters only for this query and reapplies user, tenant, target, expiry, revocation, and
    /// soft-delete predicates explicitly.
    /// </summary>
    Task<bool> HasActiveTenantContextGrantAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets active, non-deleted, non-revoked, non-expired tenant-context grant target tenant IDs
    /// whose target tenants are active and not suspended.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetActiveTenantContextTargetIdsAsync(
        Guid userId,
        CancellationToken ct = default
    );
}
