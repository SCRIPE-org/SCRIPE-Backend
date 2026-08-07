using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.Blackout;

/// <summary>Blackout repository implementation.</summary>
public class BlackoutRepository : Repository<Entity, Guid>, IBlackoutRepository
{
    public BlackoutRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e => e.ResourceId == resourceId && e.StartUtc < endUtc && startUtc < e.EndUtc)
            .ToListAsync(ct);
}
