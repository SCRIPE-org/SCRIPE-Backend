using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>AvailabilityException repository implementation.</summary>
/// <summary>
/// Represents the AvailabilityExceptionRepository type.
/// </summary>
public class AvailabilityExceptionRepository
    : Repository<Entity, Guid>,
        IAvailabilityExceptionRepository
{
    public AvailabilityExceptionRepository(VenueDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.ResourceId == resourceId && e.StartUtc < endUtc && startUtc < e.EndUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    )
    {
        if (resourceIds.Count == 0)
            return Array.Empty<Entity>();
        return await AsNoTracking()
            .Where(e =>
                resourceIds.Contains(e.ResourceId) && e.StartUtc < endUtc && startUtc < e.EndUtc
            )
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take â€” an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (resourceId.HasValue)
        {
            query = query.Where(e => e.ResourceId == resourceId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
