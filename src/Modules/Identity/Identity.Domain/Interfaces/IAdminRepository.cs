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
    /// Get paginated list of admins with server-side filtering
    /// </summary>
    Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    );
}
