using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppReview"/> entities.
/// Supports duplicate detection, paginated listing-scoped retrieval, and aggregate rating calculation.
/// </summary>
public class AppReviewRepository : Repository<AppReview, Guid>, IAppReviewRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppReviewRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Checks whether a specific user has already reviewed the given listing.
    /// Used to enforce the one-review-per-user-per-app business rule.
    /// </summary>
    public async Task<AppReview?> GetByUserAndListingAsync(
        Guid userId,
        Guid appListingId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.AppListingId == appListingId, ct);
    }

    /// <summary>
    /// Returns a paginated list of reviews for a specific listing, including reply presence.
    /// Sorted by creation date descending (newest first).
    /// </summary>
    public async Task<(List<AppReview> Items, int Total)> GetPagedByListingAsync(
        Guid appListingId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(r => r.AppListing)
            .Include(r => r.Reply)
            .Where(r => r.AppListingId == appListingId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    /// <summary>
    /// Computes the average rating and total review count for a listing.
    /// Used by command handlers to update denormalized counters on AppListing.
    /// Returns (0, 0) if no reviews exist.
    /// </summary>
    public async Task<(decimal AverageRating, int ReviewCount)> CalculateRatingAsync(
        Guid appListingId,
        CancellationToken ct = default
    )
    {
        var reviews = AsNoTracking().Where(r => r.AppListingId == appListingId);
        var count = await reviews.CountAsync(ct);
        if (count == 0)
            return (0, 0);

        var avg = await reviews.AverageAsync(r => (decimal)r.Rating, ct);
        return (Math.Round(avg, 2), count);
    }
}
