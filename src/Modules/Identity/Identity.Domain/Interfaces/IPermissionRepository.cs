using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Permission repository interface
/// </summary>
public interface IPermissionRepository : IRepository<Permission, Guid>
{
    /// <summary>Retrieves a permission by its unique <paramref name="resource"/> and <paramref name="action"/> pair.</summary>
    Task<Permission?> GetByCodeAsync(
        string resource,
        string action,
        CancellationToken ct = default
    );

    /// <summary>Retrieves all permissions belonging to the specified category.</summary>
    Task<IReadOnlyList<Permission>> GetByCategoryAsync(
        string category,
        CancellationToken ct = default
    );

    /// <summary>Retrieves all permissions assigned to a given role.</summary>
    Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Retrieves active permissions filtered by optional category and search text without change tracking,
    /// ordered by Category, DisplayOrder, Resource, and Action.
    /// </summary>
    Task<IReadOnlyList<Permission>> GetFilteredAsync(
        string? category,
        string? search,
        CancellationToken ct = default
    );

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
    Task<
        IReadOnlyList<(Guid Id, string? RequiredFeature, bool PlatformOnly)>
    > GetByModulesWithFeaturesAsync(IEnumerable<string> modules, CancellationToken ct = default);

    /// <summary>
    /// Get active non-deleted permission tuples including canonical <c>resource.action</c> code
    /// for all permissions in the specified modules. Used to evaluate multi-feature
    /// (<c>RequiredAnyFeatures</c>) and <c>IsGloballyAvailable</c> metadata via
    /// <see cref="Core.Application.Abstractions.IPermissionCatalogCache"/>.
    /// </summary>
    Task<
        IReadOnlyList<(Guid Id, string Code, string? RequiredFeature, bool PlatformOnly)>
    > GetByModulesWithCodesAndFeaturesAsync(
        IEnumerable<string> modules,
        CancellationToken ct = default
    ) =>
        Task.FromResult<
            IReadOnlyList<(Guid Id, string Code, string? RequiredFeature, bool PlatformOnly)>
        >(Array.Empty<(Guid Id, string Code, string? RequiredFeature, bool PlatformOnly)>());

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
