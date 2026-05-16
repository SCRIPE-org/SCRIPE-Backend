using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppCategory"/> persistence operations.
/// Provides slug-based lookup for routing and category listing with aggregate app counts.
/// </summary>
public interface IAppCategoryRepository : IRepository<AppCategory, Guid>
{
    /// <summary>
    /// Retrieves a category by its URL-safe slug (used for storefront routing).
    /// </summary>
    /// <param name="slug">The URL slug (e.g., "productivity").</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The category, or null if the slug doesn't match any category.</returns>
    Task<AppCategory?> GetBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>
    /// Returns all categories with their associated app listing count.
    /// Used for the storefront category navigation sidebar.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of (category, app count) tuples ordered by SortOrder.</returns>
    Task<List<(AppCategory Category, int AppCount)>> GetAllWithAppCountAsync(CancellationToken ct = default);
}
