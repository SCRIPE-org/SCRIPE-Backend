using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Models;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Admin repository interface for core identity queries, projections, and lifecycle lookups.
/// </summary>
public partial interface IUserRepository : IRepository<global::Identity.Domain.Entities.User, Guid>
{
    /// <summary>Gets an admin by exact username or email across default query filters.</summary>
    Task<global::Identity.Domain.Entities.User?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get admin by email within an explicit scope: the given tenant, or the platform scope
    /// (<c>TenantId == null</c>) when <paramref name="tenantId"/> is null. Bypasses ambient tenant query filters
    /// (anonymous SSO callbacks have no tenant context) and excludes soft-deleted rows.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Sets <c>LastLoginAt</c> via a set-based UPDATE (no change-tracker involvement).
    /// Use instead of <c>Update(admin)</c> for admins loaded with <see cref="GetWithRolesAsync"/>.
    /// </summary>
    Task UpdateLastLoginAtAsync(Guid adminId, DateTime utcNow, CancellationToken ct = default);

    /// <summary>
    /// Records a successful interactive session with a set-based update so parallel sign-ins do not
    /// contend on the administrator aggregate's optimistic concurrency token.
    /// </summary>
    Task RecordSuccessfulSessionAsync(
        Guid adminId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    );

    /// <summary>Checks whether the username is already claimed by another admin.</summary>
    Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Loads an admin together with its assigned roles and role permissions.</summary>
    Task<global::Identity.Domain.Entities.User?> GetWithRolesAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads an administrator's lightweight security flags and active role summaries (direct + group-inherited)
    /// in a single non-split SQL query for navigation and landing evaluation.
    /// </summary>
    Task<UserActiveRoleSummariesLookup> GetActiveRoleSummariesAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>Loads a read-only admin by ID while bypassing global tenant query filters.</summary>
    Task<global::Identity.Domain.Entities.User?> GetByIdIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>Loads a tracked admin by ID while bypassing global tenant query filters.</summary>
    Task<global::Identity.Domain.Entities.User?> GetByIdTrackedIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an admin exists (optionally within a tenant) ignoring global filters.</summary>
    Task<bool> ExistsIgnoreFiltersAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>Filters a candidate set of IDs down to admins that exist, ignoring global filters.</summary>
    Task<IReadOnlyList<Guid>> GetExistingIdsIgnoreFiltersAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated list of admins with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds. Optional normalized email aliases
    /// are search-only candidates and are not persisted or treated as identity keys.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum page size.</param>
    /// <param name="search">Optional search term.</param>
    /// <param name="isActive">Optional active-status filter.</param>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction.</param>
    /// <param name="systemAdminsOnly">If true, only return admins with IsSuperAdmin=true and no TenantId.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="emailSearchAliases">At most two normalized ASCII/Unicode IDNA search forms for a complete email query.</param>
    Task<(
        IReadOnlyList<global::Identity.Domain.Entities.User> Items,
        int TotalCount
    )> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    );

    /// <summary>
    /// Streams non-deleted admins matching optional tenant, status, privilege, and search filters
    /// ordered by username without change tracking.
    /// </summary>
    IAsyncEnumerable<global::Identity.Domain.Entities.User> StreamFilteredAsync(
        Guid? tenantId,
        bool? isActive,
        bool? isSuperAdmin,
        string? search,
        CancellationToken cancellationToken = default
    );

    /// <summary>Resolve an admin using the exact tenant scope supplied by the shared lookup registry.</summary>
    Task<global::Identity.Domain.Entities.User?> GetLookupByIdAsync(
        Guid adminId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>Batch-resolves admins by natural key (email or username) within the exact registry tenant scope.</summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>Count admins belonging to a specific tenant.</summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Count system-level admins (IsSuperAdmin=true AND TenantId=null).
    /// Global query filters auto-exclude soft-deleted admins.
    /// </summary>
    Task<int> CountSystemAdminsAsync(CancellationToken ct = default);

    /// <summary>
    /// Search admins by username (partial match) for autocomplete.
    /// Returns up to maxResults active, non-deleted admins.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> SearchByUsernameAsync(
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
    /// Gets the single protected admin for a specific tenant scope (null = System).
    /// Assumes there is only exactly one protected admin per tenant.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetProtectedAdminAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );
}
