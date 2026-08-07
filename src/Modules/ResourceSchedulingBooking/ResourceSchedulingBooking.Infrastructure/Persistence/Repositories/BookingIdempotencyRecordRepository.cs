using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.BookingIdempotencyRecord;

/// <summary>BookingIdempotencyRecord repository implementation.</summary>
public class BookingIdempotencyRecordRepository : Repository<Entity, Guid>, IBookingIdempotencyRecordRepository
{
    public BookingIdempotencyRecordRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<Entity?> GetAsync(string operationName, string key, CancellationToken ct = default) =>
        await AsNoTracking().FirstOrDefaultAsync(e => e.OperationName == operationName && e.Key == key, ct);
}
