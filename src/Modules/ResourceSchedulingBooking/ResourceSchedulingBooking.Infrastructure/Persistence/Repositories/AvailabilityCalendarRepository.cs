using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.AvailabilityCalendar;

/// <summary>AvailabilityCalendar repository implementation.</summary>
public class AvailabilityCalendarRepository : Repository<Entity, Guid>, IAvailabilityCalendarRepository
{
    public AvailabilityCalendarRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId, DateTime effectiveFrom, DateTime? effectiveTo, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e =>
            e.ResourceId == resourceId &&
            e.Status == AvailabilityCalendarStatus.Active &&
            (e.EffectiveTo == null || e.EffectiveTo > effectiveFrom) &&
            (effectiveTo == null || e.EffectiveFrom < effectiveTo.Value),
            ct);

    public async Task<Entity?> GetActiveForResourceAsync(
        Guid resourceId, DateTime instantUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId &&
                e.Status == AvailabilityCalendarStatus.Active &&
                e.EffectiveFrom <= instantUtc &&
                (e.EffectiveTo == null || e.EffectiveTo > instantUtc))
            .OrderByDescending(e => e.EffectiveFrom)
            .FirstOrDefaultAsync(ct);
}
