using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.BookingStatusHistory;

/// <summary>BookingStatusHistory repository implementation. Append-only.</summary>
public class BookingStatusHistoryRepository : Repository<Entity, Guid>, IBookingStatusHistoryRepository
{
    public BookingStatusHistoryRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }
}
