using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.Reservation;

/// <summary>Reservation repository implementation.</summary>
public class ReservationRepository : Repository<Entity, Guid>, IReservationRepository
{
    public ReservationRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<bool> ReservationNumberExistsAsync(string reservationNumber, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.ReservationNumber == reservationNumber, ct);

    public async Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId &&
                e.Status == ReservationStatus.Held &&
                e.RequestedStartUtc < endUtc &&
                startUtc < e.RequestedEndUtc)
            .ToListAsync(ct);
}
