using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.BookingRequest;

/// <summary>BookingRequest repository implementation.</summary>
public class BookingRequestRepository : Repository<Entity, Guid>, IBookingRequestRepository
{
    public BookingRequestRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<Entity?> GetByReservationIdAsync(Guid reservationId, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e => e.ReservationId == reservationId)
            .OrderByDescending(e => e.CreatedAt)
            .FirstOrDefaultAsync(ct);
}
