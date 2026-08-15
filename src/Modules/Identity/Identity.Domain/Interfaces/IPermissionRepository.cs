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

    /// <summary>
    /// Retrieves active permissions by ID in a single no-tracking query.
    /// Used by role assignment flows to avoid per-permission lookups.
    /// </summary>
    Task<IReadOnlyList<Permission>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>Get all permission IDs where RequiredModule matches.</summary>
    Task<IReadOnlyList<Guid>> GetIdsByRequiredModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get permissions for specified modules with their RequiredFeature tag and PlatformOnly flag.
    /// Used by the feature-level gate to filter permissions before granting.
    /// </summary>
    Task<IReadOnlyList<(Guid Id, string? RequiredFeature, bool PlatformOnly)>> GetByModulesWithFeaturesAsync(
        IEnumerable<string> modules,
        CancellationToken ct = default
    );

    /// <summary>Get all permission IDs that have a non-null RequiredModule.</summary>
    Task<IReadOnlyList<Guid>> GetAllModuleTaggedIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Resolve dot-separated permission codes ("resource.action") to Permission IDs.
    /// Supports wildcard patterns like "admins.*" which matches all permissions
    /// where Resource == "admins".
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsByCodesAsync(
        IEnumerable<string> codes,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get dot-separated codes ("resource.action") for every permission flagged PlatformOnly.
    /// </summary>
    Task<IReadOnlyList<string>> GetPlatformOnlyCodesAsync(CancellationToken ct = default);
}
