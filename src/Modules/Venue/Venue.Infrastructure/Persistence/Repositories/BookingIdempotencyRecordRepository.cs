using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.BookingIdempotencyRecord;

/// <summary>BookingIdempotencyRecord repository implementation.</summary>
/// <summary>
/// Represents the BookingIdempotencyRecordRepository type.
/// </summary>
public class BookingIdempotencyRecordRepository
    : Repository<Entity, Guid>,
        IBookingIdempotencyRecordRepository
{
    public BookingIdempotencyRecordRepository(VenueDbContext context)
        : base(context) { }

    public async Task<Entity?> GetAsync(
        string operationName,
        string key,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(e => e.OperationName == operationName && e.Key == key, ct);
}
