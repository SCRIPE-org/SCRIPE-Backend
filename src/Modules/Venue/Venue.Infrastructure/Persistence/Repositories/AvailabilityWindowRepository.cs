using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.AvailabilityWindow;

/// <summary>AvailabilityWindow repository implementation.</summary>
public class AvailabilityWindowRepository : Repository<Entity, Guid>, IAvailabilityWindowRepository
{
    /// <summary>Initializes a new instance of the <see cref="AvailabilityWindowRepository"/> class.</summary>
    public AvailabilityWindowRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetByCalendarIdAsync(
        Guid calendarId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.AvailabilityCalendarId == calendarId).ToListAsync(ct);
}
