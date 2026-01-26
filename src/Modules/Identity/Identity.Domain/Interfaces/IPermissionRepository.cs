using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Permission repository interface
/// </summary>
public interface IPermissionRepository : IRepository<Permission, Guid>
{
    Task<Permission?> GetByCodeAsync(string resource, string action, CancellationToken ct = default);
    Task<IReadOnlyList<Permission>> GetByCategoryAsync(string category, CancellationToken ct = default);
    Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);
}
