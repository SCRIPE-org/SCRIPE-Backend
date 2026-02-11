using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for PageDefinition entity.
/// </summary>
public interface IPageDefinitionRepository : IRepository<PageDefinition, Guid>
{
    /// <summary>
    /// Get all active page definitions ordered by Order.
    /// </summary>
    Task<IReadOnlyList<PageDefinition>> GetAllActiveAsync(CancellationToken ct = default);

    /// <summary>
    /// Get a page definition by href.
    /// </summary>
    Task<PageDefinition?> GetByHrefAsync(string href, CancellationToken ct = default);
}
