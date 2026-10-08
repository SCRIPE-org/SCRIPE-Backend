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
        CancellationToken ct = default);
}
