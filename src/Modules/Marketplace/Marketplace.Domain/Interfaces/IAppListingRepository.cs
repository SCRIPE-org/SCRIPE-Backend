using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppListing"/> persistence operations.
/// Provides storefront-specific queries including search, category filtering,
/// and featured listings retrieval.
/// </summary>
public interface IAppListingRepository : IRepository<AppListing, Guid>
{
    /// <summary>
    /// Retrieves a listing by ID including all navigation properties
    /// (developer, pricing, categories, screenshots).
    /// </summary>
    /// <param name="id">The listing ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fully-loaded listing, or null if not found.</returns>
    Task<AppListing?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns a paginated, optionally filtered list of app listings
    /// for the storefront browse experience.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="search">Optional text search across name and description.</param>
    /// <param name="categoryId">Optional category filter.</param>
    /// <param name="publishedOnly">If true, only return published listings.</param>
    /// <param name="pricingModel">Optional pricing-model filter.</param>
    /// <param name="sortBy">Optional sort key: "popular" (installs), "rating", "price", or "newest"/null (featured then creation date).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching items and total count for pagination.</returns>
    Task<(List<AppListing> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? categoryId,
        bool? publishedOnly,
        PricingModel? pricingModel,
        string? sortBy,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves the top featured app listings for the storefront hero section.
    /// </summary>
    /// <param name="limit">Maximum number of featured listings to return.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of featured listings ordered by relevance.</returns>
    Task<List<AppListing>> GetFeaturedAsync(int limit, CancellationToken ct = default);

    /// <summary>
    /// Creates a new category mapping (many-to-many join) for a listing.
    /// </summary>
    /// <param name="mapping">The category mapping entity to persist.</param>
    /// <param name="ct">Cancellation token.</param>
    Task AddCategoryMappingAsync(AppCategoryMapping mapping, CancellationToken ct = default);
}
