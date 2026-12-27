using Identity.Domain.Entities;
using Identity.Domain.Models;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Partial contract for <see cref="IUserRepository"/> covering bulk status updates and role assignments.
/// </summary>
public partial interface IUserRepository
{
    /// <summary>
    /// Bulk update IsActive status for multiple users
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="isActive">Target status</param>
    /// <param name="protectTenantGuardians">When true, skips protected tenant guardia users.</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="currentStatus">Optional current status filter (when ids is null)</param>
    /// <param name="deactivationReason">Reason for deactivation (if isActive is false)</param>
    /// <param name="deactivationReasonFilter">Filter by existing deactivation reason</param>
    /// <param name="accessibleTenantIds">Tenant scope filter, or null for platform unrestricted.</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of affected records</returns>
    Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        bool protectTenantGuardians = false,
        string? search = null,
        bool? currentStatus = null,
        string? deactivationReason = null,
        string? deactivationReasonFilter = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk soft delete users
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="isActive">Optional status filter (when ids is null)</param>
    /// <param name="accessibleTenantIds">Tenant scope filter, or null for platform unrestricted.</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of affected records</returns>
    Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk soft delete all users belonging to the specified tenant IDs.
    /// Used for cascade tenant deletion.
    /// </summary>
    Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Transfer all users from one role to another role.
    /// Used for role deletion with fallback.
    /// </summary>
    /// <param name="fromRoleId">Role ID to transfer users FROM</param>
    /// <param name="toRoleId">Role ID to transfer users TO</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of user assignments transferred</returns>
    Task<int> TransferUsersFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Hard delete all roles for a user.
    /// Used during transfer to cleanly remove old assignments.
    /// </summary>
    Task<int> RemoveAllRolesAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Hard delete all user-group memberships for a user.
    /// Used during cross-tenant transfer so prior-tenant group roles and restrictions never leak.
    /// </summary>
    Task<int> RemoveAllUserGroupsAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(0);

    /// <summary>
    /// Directly updates TenantId, IsSuperUser, and Username for a user, bypassing change tracking.
    /// Essential for cross-tenant transfers where global filters might block updates.
    /// </summary>
    Task<int> UpdateDirectAsync(
        Guid userId,
        Guid? newTenantId,
        bool isSuperUser,
        string newUsername,
        CancellationToken ct = default
    );

    /// <summary>
    /// Registers a new <see cref="UserRole"/> assignment in the <c>Added</c> state so client-generated
    /// identifiers generate <c>INSERT</c> statements instead of being misclassified as updates.
    /// </summary>
    /// <param name="userRole">The operator role assignment entity to add.</param>
    void AddUserRole(UserRole userRole);

    /// <summary>
    /// Directly inserts an UserRole without going through the User entity's navigation property.
    /// Essential for cross-tenant operations to avoid ChangeTracker issues.
    /// </summary>
    Task AddRoleDirectAsync(
        Guid userId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk insert multiple UserRoles directly without going through navigation properties.
    /// Used by SyncUserRolesCommand for Nuke & Pave pattern.
    /// </summary>
    Task AddRolesDirectAsync(IEnumerable<UserRole> roles, CancellationToken ct = default);

    /// <summary>
    /// Remove roles matching a specific scope (TenantId).
    /// Used for scoped synchronization to avoid nuking cross-tenant roles.
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="scopeTenantId">The tenant ID to scope the delete to (null for Global/System only)</param>
    /// <param name="ct">Cancellation token</param>
    Task<int> RemoveRolesByScopeAsync(
        Guid userId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get only the role IDs assigned to a user (lightweight, no entity graph loading).
    /// Use this instead of GetWithRolesAsync when only role IDs are needed.
    /// </summary>
    Task<List<Guid>> GetRoleIdsForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Gets active user role assignments that expire within the requested window.
    /// </summary>
    /// <param name="accessibleTenantIds">
    /// Tenant IDs the current caller may inspect, or null for unrestricted platform scope.
    /// </param>
    /// <param name="withinDays">Number of days from now to include in the alert window.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<ExpiringUserRoleProjection>> GetExpiringRoleAssignmentsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds,
        int withinDays,
        CancellationToken ct = default
    );
}
