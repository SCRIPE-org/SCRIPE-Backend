using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Admin repository interface
/// </summary>
public interface IAdminRepository : IRepository<Admin, Guid>
{
    Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default);

    Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
    Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of admins with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds.
    /// </summary>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction</param>
    /// <param name="systemAdminsOnly">If true, only return admins with IsSuperAdmin=true and no TenantId</param>
    Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Bulk update IsActive status for multiple admins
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
        string? search = null,
        bool? currentStatus = null,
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
        CancellationToken ct = default
    );
}
