using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Permission repository interface
/// </summary>
public interface IPermissionRepository : IRepository<Permission, Guid>
{
    Task<Permission?> GetByCodeAsync(
        string resource,
        string action,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<Permission>> GetByCategoryAsync(
        string category,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Get all permission IDs where RequiredModule matches.</summary>
    Task<IReadOnlyList<Guid>> GetIdsByRequiredModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    );

    /// <summary>Get all permission IDs that have a non-null RequiredModule.</summary>
    Task<IReadOnlyList<Guid>> GetAllModuleTaggedIdsAsync(CancellationToken ct = default);
}
