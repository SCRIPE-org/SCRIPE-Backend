using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="DeveloperProfile"/> entities.
/// Supports tenant-based lookup and paginated search across developer names and emails.
/// </summary>
public class DeveloperProfileRepository
    : Repository<DeveloperProfile, Guid>,
        IDeveloperProfileRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public DeveloperProfileRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a developer profile by the owning tenant ID with eager-loaded app listings.
    /// Returns null if no profile is registered for the tenant.
    /// </summary>
    public async Task<DeveloperProfile?> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(p => p.AppListings)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId, ct);
    }

    /// <summary>
    /// Returns a paginated list of developer profiles with optional text search
    /// across developer name and support email. Sorted by creation date descending.
    /// </summary>
    public async Task<(List<DeveloperProfile> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default,
        Guid? tenantId = null
    )
    {
        var query = AsNoTracking().Include(p => p.AppListings).AsQueryable();

        if (tenantId.HasValue)
            query = query.Where(p => p.TenantId == tenantId.Value);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p =>
                p.DeveloperName.Contains(search) || p.SupportEmail.Contains(search)
            );

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
