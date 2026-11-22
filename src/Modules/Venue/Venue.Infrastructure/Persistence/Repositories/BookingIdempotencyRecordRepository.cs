using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.BookingIdempotencyRecord;

/// <summary>BookingIdempotencyRecord repository implementation.</summary>
public class BookingIdempotencyRecordRepository
    : Repository<Entity, Guid>,
        IBookingIdempotencyRecordRepository
{
    /// <summary>Initializes a new instance of the <see cref="BookingIdempotencyRecordRepository"/> class.</summary>
    public BookingIdempotencyRecordRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<Entity?> GetAsync(
        string operationName,
        string key,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(e => e.OperationName == operationName && e.Key == key, ct);
}
