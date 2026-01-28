using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Role repository interface
/// </summary>
public interface IRoleRepository : IRepository<Role, Guid>
{
    Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Role>> GetByTenantAsync(Guid? tenantId, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    );
}
