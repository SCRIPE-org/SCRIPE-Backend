using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// UserGroup repository interface.
/// Handles CRUD, member management, role assignment, and restriction management.
/// </summary>
public interface IUserGroupRepository : IRepository<UserGroup, Guid>
{
    /// <summary>
    /// Get paginated list of user groups with server-side filtering.
    /// </summary>
    Task<(IReadOnlyList<UserGroup> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single user group with all details: members, roles (with permissions), and restrictions.
    /// </summary>
    Task<UserGroup?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns the subset of requested group IDs that currently exists.
    /// Used by assignment flows to batch validate IDs and avoid duplicate junction rows.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all user groups for a specific tenant (lightweight, no members/roles loaded).
    /// </summary>
    Task<IReadOnlyList<UserGroup>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all user groups that a specific admin belongs to.
    /// </summary>
    Task<IReadOnlyList<UserGroup>> GetGroupsForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a group code already exists within a tenant.
    /// </summary>
    Task<bool> CodeExistsInTenantAsync(
        string code,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Add members (admins) to a user group. Silently skips duplicates (idempotent).
    /// </summary>
    Task AddMembersAsync(Guid groupId, IEnumerable<Guid> adminIds, CancellationToken ct = default);

    /// <summary>
    /// Remove a member (admin) from a user group.
    /// Returns true if removed, false if not found (idempotent).
    /// </summary>
    Task<bool> RemoveMemberAsync(Guid groupId, Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Set the roles for a user group (nuke-and-pave: removes all existing, inserts new).
    /// </summary>
    Task SetRolesAsync(Guid groupId, IEnumerable<Guid> roleIds, CancellationToken ct = default);

    /// <summary>
    /// Set the restrictions for a user group (nuke-and-pave: removes all existing, inserts new).
    /// </summary>
    Task SetRestrictionsAsync(
        Guid groupId,
        IEnumerable<UserGroupRestriction> restrictions,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted <see cref="UserGroupRestriction"/>, on a non-deleted group, whose
    /// <c>PermissionCode</c> resolves to <paramref name="permissionResource"/> -- across
    /// ALL groups in ALL tenants. <c>PermissionCode</c> may be stored as a bare resource or
    /// a full <c>resource.action</c> code (both shapes exist; the Application-layer merge
    /// that combines role- and group-level restrictions already does a
    /// <c>PermissionCode.Split('.')[0]</c> to normalize this), so both are matched here.
    /// Backs Tier 1 field-level-security ruling R6's write-side guard, same purpose as
    /// <see cref="IRolePermissionRepository.GetActiveWithRestrictedFieldsByResourceAsync"/>
    /// for the group-restriction half of the merge.
    /// </summary>
    Task<List<UserGroupRestriction>> GetActiveRestrictionsByResourceAsync(
        string permissionResource,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count user groups belonging to a specific tenant.
    /// </summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get all admin IDs that are members of a specific group.
    /// Used for cache invalidation when group roles/restrictions change.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetMemberAdminIdsAsync(Guid groupId, CancellationToken ct = default);

    /// <summary>
    /// Bulk soft delete all user groups belonging to the specified tenant IDs.
    /// Used for cascade tenant deletion.
    /// </summary>
    Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk soft delete user groups by their IDs.
    /// If cascadeAdmins is true, also soft deletes the admins assigned to these groups.
    /// </summary>
    Task<int> BulkDeleteAsync(
        IEnumerable<Guid> groupIds,
        bool cascadeAdmins = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk update the IsActive status of user groups by their IDs.
    /// If cascadeAdmins is true, also updates the status of admins assigned to these groups.
    /// </summary>
    Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid> groupIds,
        bool isActive,
        bool cascadeAdmins = false,
        CancellationToken ct = default
    );
}
