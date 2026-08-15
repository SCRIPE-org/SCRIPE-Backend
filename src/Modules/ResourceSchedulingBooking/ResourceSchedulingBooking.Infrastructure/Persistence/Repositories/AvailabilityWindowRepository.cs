using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.AvailabilityWindow;

/// <summary>AvailabilityWindow repository implementation.</summary>
public class AvailabilityWindowRepository : Repository<Entity, Guid>, IAvailabilityWindowRepository
{
    public AvailabilityWindowRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByCalendarIdAsync(Guid calendarId, CancellationToken ct = default) =>
        await AsNoTracking().Where(e => e.AvailabilityCalendarId == calendarId).ToListAsync(ct);
}
