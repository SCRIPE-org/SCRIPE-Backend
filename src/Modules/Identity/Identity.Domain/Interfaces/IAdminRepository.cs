using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Models;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Admin repository interface
/// </summary>
public interface IAdminRepository : IRepository<Admin, Guid>
{
    Task<Admin?> GetByUsernameOrEmailAsync(string identifier, CancellationToken ct = default);
    Task<Admin?> GetByIdentifierForLoginAsync(
        string identifier,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get admin by email. When tenantId is provided, filters to that tenant only.
    /// When tenantId is null, returns the first match (platform admin first).
    /// </summary>
    Task<Admin?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
    Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default);
    Task<Admin?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default);
    Task<Admin?> GetByIdTrackedIgnoreFiltersAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsIgnoreFiltersAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<Guid>> GetExistingIdsIgnoreFiltersAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an admin by ID for account setup operations, bypassing global tenant query filters
    /// and eagerly loading Tenant information.
    /// Tracked by change tracker so setup token updates can be saved.
    /// </summary>
    Task<Admin?> GetByIdForAccountSetupAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of admins with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds. Optional normalized email aliases
    /// are search-only candidates and are not persisted or treated as identity keys.
    /// </summary>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction</param>
    /// <param name="systemAdminsOnly">If true, only return admins with IsSuperAdmin=true and no TenantId</param>
    /// <param name="emailSearchAliases">At most two normalized ASCII/Unicode IDNA search forms for a complete email query.</param>
    Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    );

    /// <summary>Resolve an admin using the exact tenant scope supplied by the shared lookup registry.</summary>
    Task<Admin?> GetLookupByIdAsync(
        Guid adminId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>Batch-resolves admins by natural key (email or username) within the exact registry tenant scope.</summary>
    Task<IReadOnlyList<Admin>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk update IsActive status for multiple admins
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="isActive">Target status</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="currentStatus">Optional current status filter (when ids is null)</param>
    /// <param name="deactivationReason">Reason for deactivation (if isActive is false)</param>
    /// <param name="deactivationReasonFilter">Filter by existing deactivation reason</param>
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
    /// Bulk soft delete admins
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="isActive">Optional status filter (when ids is null)</param>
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
    /// Bulk soft delete all admins belonging to the specified tenant IDs.
    /// Used for cascade tenant deletion.
    /// </summary>
    Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Transfer all admins from one role to another role.
    /// Used for role deletion with fallback.
    /// </summary>
    /// <param name="fromRoleId">Role ID to transfer admins FROM</param>
    /// <param name="toRoleId">Role ID to transfer admins TO</param>
    /// <returns>Number of admin assignments transferred</returns>
    Task<int> TransferAdminsFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count admins belonging to a specific tenant.
    /// </summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Count system-level admins (IsSuperAdmin=true AND TenantId=null).
    /// Global query filters auto-exclude soft-deleted admins.
    /// </summary>
    Task<int> CountSystemAdminsAsync(CancellationToken ct = default);

    /// <summary>
    /// Hard delete all roles for an admin.
    /// Used during transfer to cleanly remove old assignments.
    /// </summary>
    Task<int> RemoveAllRolesAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Directly updates TenantId, IsSuperAdmin, and Username for an admin, bypassing change tracking.
    /// Essential for cross-tenant transfers where global filters might block updates.
    /// </summary>
    Task<int> UpdateDirectAsync(
        Guid adminId,
        Guid? newTenantId,
        bool isSuperAdmin,
        string newUsername,
        CancellationToken ct = default
    );

    /// <summary>
    /// Directly inserts an AdminRole without going through the Admin entity's navigation property.
    /// Essential for cross-tenant operations to avoid ChangeTracker issues.
    /// </summary>
    Task AddRoleDirectAsync(
        Guid adminId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk insert multiple AdminRoles directly without going through navigation properties.
    /// Used by SyncAdminRolesCommand for Nuke & Pave pattern.
    /// </summary>
    Task AddRolesDirectAsync(IEnumerable<AdminRole> roles, CancellationToken ct = default);

    /// <summary>
    /// Remove roles matching a specific scope (TenantId).
    /// Used for scoped synchronization to avoid nuking cross-tenant roles.
    /// </summary>
    /// <param name="adminId">Admin ID</param>
    /// <param name="scopeTenantId">The tenant ID to scope the delete to (null for Global/System only)</param>
    Task<int> RemoveRolesByScopeAsync(
        Guid adminId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Search admins by username (partial match) for autocomplete.
    /// Returns up to maxResults active, non-deleted admins.
    /// </summary>
    Task<IReadOnlyList<Admin>> SearchByUsernameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    );

    /// <summary>
    /// Lightweight count of admins matching filters (NO Include/eager loading).
    /// Use this instead of GetPagedAsync when only the count is needed.
    /// </summary>
    Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get only the role IDs assigned to an admin (lightweight, no entity graph loading).
    /// Use this instead of GetWithRolesAsync when only role IDs are needed.
    /// </summary>
    Task<List<Guid>> GetRoleIdsForAdminAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Gets the single protected admin for a specific tenant scope (null = System).
    /// Assumes there is only exactly one protected admin per tenant.
    /// </summary>
    Task<Admin?> GetProtectedAdminAsync(Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get an admin by their account setup token hash.
    /// Used for the token-based account activation flow.
    /// </summary>
    Task<Admin?> GetBySetupTokenHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Find all admin records with the given email across ALL tenants (including platform).
    /// Used by the credentials-first workspace discovery flow.
    /// Returns active, non-deleted admins ordered: platform admin first, then tenant admins.
    /// </summary>
    Task<IReadOnlyList<Admin>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find all admin records matching an email across all tenants and validate their password.
    /// Used for the multi-workspace login flow: validate creds → return workspace list.
    /// Returns all admins whose password hash matches (not locked out, active, activated).
    /// </summary>
    Task<IReadOnlyList<Admin>> GetAllByEmailForLoginDiscoveryAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets active admin role assignments that expire within the requested window.
    /// </summary>
    /// <param name="accessibleTenantIds">
    /// Tenant IDs the current caller may inspect, or null for unrestricted platform scope.
    /// </param>
    /// <param name="withinDays">Number of days from now to include in the alert window.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<ExpiringAdminRoleProjection>> GetExpiringRoleAssignmentsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds,
        int withinDays,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an admin by their passwordless magic-link login token hash.
    /// Includes Tenant navigation for suspension checks.
    /// Returns null if not found, expired, or already consumed.
    /// </summary>
    Task<Admin?> GetByMagicLinkTokenHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Get ALL admins that share the same magic-link token hash.
    /// Used for multi-workspace magic-link: one token is stored on every admin record
    /// for the email. Returns all non-expired records so the verify handler can decide
    /// whether to issue JWT directly (single) or show workspace picker (multiple).
    /// Includes Tenant and Settings navigation properties.
    /// </summary>
    Task<IReadOnlyList<Admin>> GetAllByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find all admin records matching an identifier (email, username, or phone)
    /// across ALL tenants. Used by phone OTP and other passwordless flows to discover
    /// workspaces when no tenantId is specified in the request.
    /// Returns active, non-deleted admins ordered: platform admin first, then tenant admins.
    /// Includes Tenant and Tenant.Settings navigation for workspace picker display.
    /// </summary>
    Task<IReadOnlyList<Admin>> FindByIdentifierAcrossTenantsAsync(
        string identifier,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single admin by email, bypassing the global tenant query filter.
    /// Used for anonymous flows (password reset, account recovery) where CurrentTenantId is null
    /// and the normal tenant filter would hide tenant admins.
    /// When tenantId is provided: returns the admin for that specific tenant.
    /// When tenantId is null: returns platform admin first, then any match.
    /// Returns a tracked entity so modifications can be saved via UnitOfWork.
    /// </summary>
    Task<Admin?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get ALL admins matching an email across ALL tenants, bypassing the global tenant query filter.
    /// Returns tracked entities (no AsNoTracking) so they can be modified and saved.
    /// Used for multi-workspace password reset where multiple admin records must be updated.
    /// Includes Tenant navigation for display and scope validation.
    /// </summary>
    Task<IReadOnlyList<Admin>> GetAllByEmailForPasswordResetAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Directly updates MagicLinkTokenHash and MagicLinkTokenExpiry for a set of admin IDs
    /// via a single SQL UPDATE, bypassing EF change tracking.
    /// Required because FindByEmailAcrossTenantsAsync returns AsNoTracking entities;
    /// modifying them and calling SaveChanges silently writes nothing.
    /// </summary>
    Task UpdateMagicLinkTokenAsync(
        IReadOnlyList<Guid> adminIds,
        string tokenHash,
        DateTime expiry,
        CancellationToken ct = default
    );
}
