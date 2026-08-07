using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.BookingHold;

/// <summary>BookingHold repository implementation.</summary>
public class BookingHoldRepository : Repository<Entity, Guid>, IBookingHoldRepository
{
    public BookingHoldRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<Entity?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default) =>
        await AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);
}
