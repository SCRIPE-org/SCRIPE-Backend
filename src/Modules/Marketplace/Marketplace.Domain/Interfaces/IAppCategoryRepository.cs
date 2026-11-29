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
    /// Returns the subset of requested category IDs that currently exists.
    /// Used to batch validate listing category assignments.
    /// </summary>
    /// <param name="ids">Requested category identifiers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Existing category IDs from the requested set.</returns>
    Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a category by ID with its associated app listing count.
    /// </summary>
    /// <param name="id">The category identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The category and app count, or null if the category doesn't exist.</returns>
    Task<(AppCategory Category, int AppCount)?> GetByIdWithAppCountAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns all categories with their associated app listing count.
    /// Used for the storefront category navigation sidebar.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of (category, app count) tuples ordered by SortOrder.</returns>
    Task<List<(AppCategory Category, int AppCount)>> GetAllWithAppCountAsync(
        CancellationToken ct = default
    );
}
