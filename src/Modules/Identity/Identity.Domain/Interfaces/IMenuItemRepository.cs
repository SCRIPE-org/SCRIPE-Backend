using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for MenuItem entity.
/// </summary>
public interface IMenuItemRepository : IRepository<MenuItem, Guid>
{
    /// <summary>
    /// Get all active menu items (non-deleted).
    /// </summary>
    Task<IReadOnlyList<MenuItem>> GetAllActiveAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all menu items including inactive (non-deleted only). For admin management.
    /// </summary>
    Task<IReadOnlyList<MenuItem>> GetAllIncludingInactiveAsync(CancellationToken ct = default);

    /// <summary>
    /// Get menu item by slug.
    /// </summary>
    Task<MenuItem?> GetBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>
    /// Check if slug exists.
    /// </summary>
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId = null, CancellationToken ct = default);
}
