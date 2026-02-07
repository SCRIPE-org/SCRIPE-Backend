using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

public interface IRolePermissionRepository
{
    Task<List<RolePermission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);
    Task AddAsync(RolePermission rolePermission, CancellationToken ct = default);
    Task DeleteAsync(RolePermission rolePermission, CancellationToken ct = default);
    Task<RolePermission?> GetAsync(Guid roleId, Guid permissionId, CancellationToken ct = default);
}
