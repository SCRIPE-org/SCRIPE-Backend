using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>AvailabilityException repository implementation.</summary>
public class AvailabilityExceptionRepository
    : Repository<Entity, Guid>,
        IAvailabilityExceptionRepository
{
    /// <summary>Initializes a new instance of the <see cref="AvailabilityExceptionRepository"/> class.</summary>
    public AvailabilityExceptionRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.ResourceId == resourceId && e.StartUtc < endUtc && startUtc < e.EndUtc)
            .ToListAsync(ct);

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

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
