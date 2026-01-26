using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Site repository interface
/// </summary>
public interface ISiteRepository : IRepository<Site, Guid>
{
    Task<Site?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetChildrenAsync(Guid parentId, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetDescendantsAsync(Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyList<Site>> GetAncestorsAsync(Guid siteId, CancellationToken ct = default);
    Task<Site?> GetRootAsync(Guid siteId, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);
}
