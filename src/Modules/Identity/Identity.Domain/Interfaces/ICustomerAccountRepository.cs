using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// User repository interface
/// </summary>
public interface ICustomerAccountRepository : IRepository<CustomerAccount, Guid>
{
    /// <summary>Gets a user by username or email.</summary>
    Task<CustomerAccount?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    );

    /// <summary>
    /// Records a successful interactive session with a set-based update so parallel sign-ins do not
    /// contend on the user aggregate's optimistic concurrency token.
    /// </summary>
    Task RecordSuccessfulSessionAsync(
        Guid customerAccountId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get user by email. When tenantId is provided, filters to that tenant only.
    /// When tenantId is null, searches across all tenants (bypasses the ambient tenant
    /// filter — only safe to call unscoped from a context that has independently verified
    /// the caller may search globally, e.g. a system-wide/platform-managed SSO provider).
    /// </summary>
    Task<CustomerAccount?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads an untracked user (including soft-deleted rows and Tenant metadata) by ID,
    /// bypassing ambient tenant query filters. Used by OIDC token/session re-validation.
    /// </summary>
    Task<CustomerAccount?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a tracked, recovery-eligible user by normalized email across active workspaces,
    /// including the owning Tenant navigation, for password reset flows.
    /// </summary>
    Task<CustomerAccount?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a tracked, active user (including owning <see cref="Tenant"/>) by email for
    /// email-verification workflows, scoped to <paramref name="tenantId"/> when provided and
    /// prioritizing unverified accounts otherwise.
    /// </summary>
    Task<CustomerAccount?> GetByEmailForVerificationAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a tracked, active user (including owning <see cref="Tenant"/>) by phone number for
    /// phone-verification workflows, scoped to <paramref name="tenantId"/> when provided and
    /// prioritizing unverified accounts otherwise.
    /// </summary>
    Task<CustomerAccount?> GetByPhoneForVerificationAsync(
        string phoneNumber,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Safely attaches a detached <see cref="CustomerAccount"/> without severing tracked navigations,
    /// marking only mutated password and lockout scalar fields as modified.
    /// </summary>
    void MarkPasswordCredentialsUpdated(CustomerAccount customerAccount);

    /// <summary>
    /// Loads a tracked, non-deleted user together with its owning Tenant by ID,
    /// bypassing ambient tenant query filters. Used by external login and passwordless 2FA completion.
    /// </summary>
    Task<CustomerAccount?> GetByIdTrackedWithTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Finds all tracked, non-deleted users with the given email across all tenants,
    /// eagerly loading each user's Tenant. Used by built-in external login auto-linking
    /// to detect cross-tenant email ambiguity before linking.
    /// </summary>
    Task<IReadOnlyList<CustomerAccount>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>Gets a user by phone number.</summary>
    Task<CustomerAccount?> GetByPhoneAsync(string phone, CancellationToken ct = default);

    /// <summary>Gets a user matching the specified normalized phone number.</summary>
    Task<CustomerAccount?> GetByPhoneNumberAsync(
        string phoneNumber,
        CancellationToken ct = default
    );

    /// <summary>Checks whether a username is already taken by another user.</summary>
    Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an email address is already registered to another user.</summary>
    Task<bool> EmailExistsAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated list of users with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds.
    /// </summary>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction</param>
    Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated, server-sorted list of users using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        IReadOnlyList<Guid>? accessibleTenantIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, isActive, accessibleTenantIds, ct);

    /// <summary>
    /// Lookup-only query using the exact tenant set resolved by the shared lookup registry,
    /// including hierarchy tenants beyond the ambient home-tenant filter. Applies optional normalized
    /// email aliases only within the search predicate; it does not persist or treat them as identity keys.
    /// </summary>
    /// <param name="emailSearchAliases">At most two normalized ASCII/Unicode IDNA search forms for a complete email query.</param>
    Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    );

    /// <summary>Lookup-only resolution constrained to the exact registry-authorized tenant set.</summary>
    Task<CustomerAccount?> GetLookupByIdAsync(
        Guid customerAccountId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>Batch-resolves users by natural key (email or username) constrained to the exact registry-authorized tenant set.</summary>
    Task<IReadOnlyList<CustomerAccount>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk update IsActive status for multiple users
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="isActive">Target status</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="currentStatus">Optional current status filter (when ids is null)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of affected records</returns>
    Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? currentStatus = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk soft delete users
    /// </summary>
    /// <param name="ids">Specific IDs or null for all matching filter</param>
    /// <param name="allowedTenantIds">Optional list of tenant IDs to limit scope (null = global/all)</param>
    /// <param name="search">Optional search filter (when ids is null)</param>
    /// <param name="isActive">Optional status filter (when ids is null)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of affected records</returns>
    Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? isActive = null,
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
    /// Lightweight count of users matching filters (NO Include/eager loading).
    /// Use this instead of GetPagedAsync when only the count is needed.
    /// </summary>
    Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );
}
