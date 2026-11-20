using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.BookingRequest;

/// <summary>BookingRequest repository implementation.</summary>
public class BookingRequestRepository : Repository<Entity, Guid>, IBookingRequestRepository
{
    /// <summary>Initializes a new instance of the <see cref="BookingRequestRepository"/> class.</summary>
    public BookingRequestRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<Entity?> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.ReservationId == reservationId)
            .OrderByDescending(e => e.CreatedAt)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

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
