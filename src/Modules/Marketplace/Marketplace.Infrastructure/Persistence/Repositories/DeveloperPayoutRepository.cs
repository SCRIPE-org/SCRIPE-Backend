using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="DeveloperPayout"/> entities.
/// Provides paginated retrieval scoped to a specific developer profile for the earnings dashboard.
/// </summary>
public class DeveloperPayoutRepository
    : Repository<DeveloperPayout, Guid>,
        IDeveloperPayoutRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public DeveloperPayoutRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Returns a paginated list of payouts for the specified developer.
    /// Sorted by payout period end date descending (most recent first).
    /// Eager-loads the developer profile for display name mapping.
    /// </summary>
    public async Task<(List<DeveloperPayout> Items, int Total)> GetPagedByDeveloperAsync(
        Guid developerProfileId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(p => p.DeveloperProfile)
            .Where(p => p.DeveloperProfileId == developerProfileId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PeriodEnd)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
