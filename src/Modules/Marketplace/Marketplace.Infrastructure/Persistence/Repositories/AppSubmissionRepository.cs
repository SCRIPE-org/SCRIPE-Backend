using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppSubmission"/> entities.
/// Provides detail loading with review tasks, pending-submission lookup, and paginated admin queue retrieval.
/// </summary>
public class AppSubmissionRepository : Repository<AppSubmission, Guid>, IAppSubmissionRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppSubmissionRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Loads a submission with its associated listing and review task for the admin detail view.
    /// Uses tracked context to allow mutation (approve/reject).
    /// </summary>
    public async Task<AppSubmission?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Include(s => s.AppListing!)
                .ThenInclude(l => l.DeveloperProfile)
            .Include(s => s.ReviewTask)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    /// <summary>
    /// Checks for an existing pending (Submitted) submission for the given listing.
    /// Used to prevent duplicate submissions before a review cycle completes.
    /// </summary>
    public async Task<AppSubmission?> GetPendingByListingAsync(
        Guid appListingId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.AppListingId == appListingId && s.Status == SubmissionStatus.Submitted,
                ct
            );
    }

    /// <summary>
    /// Returns a paginated list of submissions for the admin review queue.
    /// Optionally filters by submission status and owning developer profile. Sorted by submission date descending.
    /// </summary>
    public async Task<(List<AppSubmission> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        SubmissionStatus? status,
        CancellationToken ct = default,
        Guid? developerProfileId = null
    )
    {
        var query = AsNoTracking()
            .Include(s => s.AppListing)
            .Include(s => s.ReviewTask)
            .AsQueryable();

        if (developerProfileId.HasValue)
            query = query.Where(s =>
                s.AppListing != null && s.AppListing.DeveloperProfileId == developerProfileId.Value
            );

        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.SubmittedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
