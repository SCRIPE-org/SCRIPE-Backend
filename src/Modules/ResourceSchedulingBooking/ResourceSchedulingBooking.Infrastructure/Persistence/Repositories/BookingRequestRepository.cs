using Core.Domain.Specifications;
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

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? reservationId = null, CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (reservationId.HasValue)
        {
            query = query.Where(e => e.ReservationId == reservationId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
