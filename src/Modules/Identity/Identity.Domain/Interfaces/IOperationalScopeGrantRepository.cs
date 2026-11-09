using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>Identity persistence abstraction for active, tenant-bound operational grants.</summary>
/// <summary>
/// Represents the IOperationalScopeGrantRepository type.
/// </summary>
public interface IOperationalScopeGrantRepository : IRepository<OperationalScopeGrant, Guid>
{
    Task<IReadOnlyList<OperationalScopeGrant>> GetActiveForAdminAndTenantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks the exact tenant-context grant tuple. The implementation bypasses ambient tenant
    /// filters only for this query and reapplies admin, tenant, target, expiry, revocation, and
    /// soft-delete predicates explicitly.
    /// </summary>
    Task<bool> HasActiveTenantContextGrantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    );
}
