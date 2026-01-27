using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Tenant repository interface
/// </summary>
public interface ITenantRepository : IRepository<Tenant, Guid>
{
    Task<Tenant?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);
    Task<IReadOnlyList<Tenant>> GetChildrenAsync(Guid parentId, CancellationToken ct = default);
    Task<IReadOnlyList<Tenant>> GetHierarchyAsync(Guid tenantId, CancellationToken ct = default);
}
