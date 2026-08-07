using Core.Domain.Specifications;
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

    // IgnoreQueryFilters: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors above would silently see nothing for a real tenant —
    // R-04 / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).
    public async Task<int> TryExpireHeldReservationAsync(
        Guid tenantId, Guid reservationId, CancellationToken ct = default) =>
        await AsQueryableIgnoreFilters()
            .Where(e => e.Id == reservationId && e.TenantId == tenantId && e.Status == ReservationStatus.Held)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.Status, ReservationStatus.Expired), ct);

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? resourceId = null, CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (resourceId.HasValue)
        {
            query = query.Where(e => e.ResourceId == resourceId.Value);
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
