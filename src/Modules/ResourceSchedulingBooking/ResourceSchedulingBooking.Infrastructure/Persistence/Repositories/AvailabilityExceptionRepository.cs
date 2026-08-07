using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.AvailabilityException;

/// <summary>AvailabilityException repository implementation.</summary>
public class AvailabilityExceptionRepository : Repository<Entity, Guid>, IAvailabilityExceptionRepository
{
    public AvailabilityExceptionRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e => e.ResourceId == resourceId && e.StartUtc < endUtc && startUtc < e.EndUtc)
            .ToListAsync(ct);
}
