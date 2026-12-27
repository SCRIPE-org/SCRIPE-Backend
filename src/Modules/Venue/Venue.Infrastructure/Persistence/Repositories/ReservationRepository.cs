using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>Reservation repository implementation.</summary>
public partial class ReservationRepository : Repository<Entity, Guid>, IReservationRepository
{
    /// <summary>Initializes a new instance of the <see cref="ReservationRepository"/> class.</summary>
    public ReservationRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<bool> ReservationNumberExistsAsync(
        string reservationNumber,
        CancellationToken ct = default
    ) => await AsNoTracking().AnyAsync(e => e.ReservationNumber == reservationNumber, ct);

    // VEN-11A.1: all three of D-01's capacity-holding states, not just Held. Spelled out as an
    // explicit disjunction rather than a negated-terminal test, because the excluded set includes
    // Draft, Requested and PendingApproval — all non-terminal, none of which hold capacity. See
    // IReservationRepository for why an omission here is a double-allocation defect rather than a
    // missing row.
    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId
                && (
                    e.Status == ReservationStatus.Held
                    || e.Status == ReservationStatus.Confirmed
                    || e.Status == ReservationStatus.CheckedIn
                )
                && e.RequestedStartUtc < endUtc
                && startUtc < e.RequestedEndUtc
            )
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid excludedReservationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId
                && e.Id != excludedReservationId
                && (
                    e.Status == ReservationStatus.Held
                    || e.Status == ReservationStatus.Confirmed
                    || e.Status == ReservationStatus.CheckedIn
                )
                && e.RequestedStartUtc < endUtc
                && startUtc < e.RequestedEndUtc
            )
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<OperationsCalendarAllocationPage> GetOperationsCalendarAllocationsAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime fromUtc,
        DateTime toUtc,
        DateTime asOfUtc,
        int maxBlocks,
        CancellationToken ct = default
    )
    {
        if (resourceIds.Count == 0 || maxBlocks < 1)
            return new OperationsCalendarAllocationPage([], false);

        var activeHolds = Context
            .Set<BookingHold>()
            .AsNoTracking()
            .Where(hold => hold.Status == BookingHoldStatus.Active && hold.ExpiresAtUtc > asOfUtc);

        var rows = await AsNoTracking()
            .Where(reservation =>
                resourceIds.Contains(reservation.ResourceId)
                && (
                    reservation.Status == ReservationStatus.Held
                    || reservation.Status == ReservationStatus.Confirmed
                    || reservation.Status == ReservationStatus.CheckedIn
                )
                && reservation.RequestedStartUtc < toUtc
                && fromUtc < reservation.RequestedEndUtc
                && (
                    reservation.Status != ReservationStatus.Held
                    || activeHolds.Any(hold => hold.ReservationId == reservation.Id)
                )
            )
            .OrderBy(reservation => reservation.ResourceId)
            .ThenBy(reservation => reservation.RequestedStartUtc)
            .ThenBy(reservation => reservation.RequestedEndUtc)
            .ThenBy(reservation => reservation.Id)
            .Take(maxBlocks + 1)
            .Select(reservation => new
            {
                Reservation = reservation,
                HoldExpiresAtUtc = reservation.Status == ReservationStatus.Held
                    ? activeHolds
                        .Where(hold => hold.ReservationId == reservation.Id)
                        .Select(hold => (DateTime?)hold.ExpiresAtUtc)
                        .FirstOrDefault()
                    : null,
            })
            .ToListAsync(ct);

        var isTruncated = rows.Count > maxBlocks;
        var items = rows.Take(maxBlocks)
            .Select(row => new OperationsCalendarAllocation(row.Reservation, row.HoldExpiresAtUtc))
            .ToList();
        return new OperationsCalendarAllocationPage(items, isTruncated);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        Guid? customerContactId = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (resourceId.HasValue)
        {
            query = query.Where(e => e.ResourceId == resourceId.Value);
        }

        if (customerContactId.HasValue)
        {
            query = query.Where(e => e.CustomerContactId == customerContactId.Value);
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
