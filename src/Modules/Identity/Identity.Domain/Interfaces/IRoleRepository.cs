using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Role repository interface
/// </summary>
public interface IRoleRepository : IRepository<Role, Guid>
{
    /// <summary>Gets a role by its unique code within the active tenant scope.</summary>
    Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default);

    /// <summary>Loads a role together with its permission assignments.</summary>
    Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default);

    /// <summary>Lists all roles belonging to the specified tenant or platform scope.</summary>
    Task<IReadOnlyList<Role>> GetByTenantAsync(Guid? tenantId, CancellationToken ct = default);

    /// <summary>Gets the super-admin role configured for the specified tenant or platform scope.</summary>
    Task<Role?> GetTenantSuperAdminRoleAsync(Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Gets a role by ID bypassing tenant isolation filters.
    /// Used by system-level event handlers (e.g. SubscriptionChangedEventHandler) that
    /// operate on tenant data from a system admin context (CurrentTenantId = null).
    /// </summary>
    Task<Role?> GetByIdIgnoringFiltersAsync(Guid id, CancellationToken ct = default);

    /// <summary>Checks whether a role code is already used by another role.</summary>
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>
    /// Checks whether a role code is already used within an explicit tenant scope (or platform scope
    /// when <paramref name="tenantId"/> is null), bypassing ambient tenant query filters.
    /// </summary>
    Task<bool> CodeExistsAsync(
        string code,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the subset of requested role IDs that currently exists.
    /// Used by assignment flows to batch validate IDs and avoid duplicate junction rows.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves active roles by ID in a single no-tracking query.
    /// Used by assignment flows that need role metadata for validation.
    /// </summary>
    Task<IReadOnlyList<Role>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of roles with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds.
    /// </summary>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction</param>
    /// <param name="strictTenantFilter">When true, strictly matches tenantId (including null for system roles)</param>
    Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated, server-sorted list of roles using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        bool strictTenantFilter,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            tenantId,
            search,
            accessibleTenantIds,
            strictTenantFilter,
            ct
        );

    /// <summary>
    /// Count how many admins have this role assigned
    /// </summary>
    Task<int> CountAdminsWithRoleAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Bulk soft delete all roles belonging to the specified tenant IDs.
    /// Used for cascade tenant deletion.
    /// </summary>
    Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all admin IDs that have this role assigned.
    /// Used for role deletion with fallback.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAdminIdsByRoleIdAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Count roles belonging to a specific tenant.
    /// </summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get all role permissions, including soft-deleted ones.
    /// Used for resurrection logic to avoid unique constraint violations.
    /// </summary>
    Task<List<RolePermission>> GetRolePermissionsIncludingDeletedAsync(
        Guid roleId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Hard delete all permissions for a role (ignoring filters).
    /// Used for clean re-assignment/concurrency fix.
    /// </summary>
    Task<int> RemoveAllPermissionsDirectAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Bulk insert permissions directly to DbSet (bypassing navigation property).
    /// </summary>
    Task AddPermissionsDirectAsync(
        IEnumerable<RolePermission> permissions,
        CancellationToken ct = default
    );

    /// <summary>
    /// Search roles by name (partial match) for autocomplete.
    /// Returns up to maxResults active, non-deleted roles.
    /// </summary>
    Task<IReadOnlyList<Role>> SearchByNameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    );

    /// <summary>
    /// Lightweight count of roles matching filters (NO Include/eager loading).
    /// Use this instead of GetPagedAsync when only the count is needed.
    /// </summary>
    Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk soft delete roles by their IDs, skipping system and undeletable roles.
    /// </summary>
    Task<int> BulkDeleteAsync(IEnumerable<Guid> roleIds, CancellationToken ct = default);

    /// <summary>
    /// Updates <see cref="Role.DefaultLandingTarget"/> and advances concurrency tokens for all non-deleted roles
    /// matching <paramref name="oldMenuTarget"/> before unit-of-work persistence.
    /// </summary>
    Task<int> UpdateLandingTargetByMenuSlugAsync(
        string oldMenuTarget,
        string newMenuTarget,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves an active non-deleted role matching <paramref name="code"/> for a specific tenant or
    /// system-wide platform role (preferring the tenant-scoped role), ignoring ambient query filters.
    /// </summary>
    Task<Role?> GetByCodeForTenantOrSystemAsync(
        string code,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Lists all active non-deleted role identifiers belonging to <paramref name="tenantId"/>,
    /// bypassing ambient tenant query filters for system-level subscription synchronization.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetIdsByTenantIgnoringFiltersAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>());
}
