using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppReview"/> persistence operations.
/// Provides duplicate detection, listing-scoped queries, and aggregate rating calculations.
/// </summary>
public interface IAppReviewRepository : IRepository<AppReview, Guid>
{
    /// <summary>
    /// Checks if a user has already reviewed a specific listing (one review per user per app).
    /// </summary>
    /// <param name="userId">The reviewing user's ID.</param>
    /// <param name="appListingId">The listing ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The existing review, or null if the user hasn't reviewed this listing.</returns>
    Task<AppReview?> GetByUserAndListingAsync(
        Guid userId,
        Guid appListingId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns a paginated list of reviews for a specific app listing.
    /// </summary>
    /// <param name="appListingId">The listing to get reviews for.</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching reviews and total count for pagination.</returns>
    Task<(List<AppReview> Items, int Total)> GetPagedByListingAsync(
        Guid appListingId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Calculates the aggregate average rating and total review count for a listing.
    /// Used to update the denormalized fields on <see cref="AppListing"/>.
    /// </summary>
    /// <param name="appListingId">The listing to calculate ratings for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tuple of (average rating 1.0–5.0, total review count).</returns>
    Task<(decimal AverageRating, int ReviewCount)> CalculateRatingAsync(
        Guid appListingId,
        CancellationToken ct = default
    );
}
