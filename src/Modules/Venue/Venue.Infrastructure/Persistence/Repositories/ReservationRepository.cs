using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>Reservation repository implementation.</summary>
/// <summary>
/// Represents the ReservationRepository type.
/// </summary>
public class ReservationRepository : Repository<Entity, Guid>, IReservationRepository
{
    public ReservationRepository(VenueDbContext context)
        : base(context) { }

    public async Task<bool> ReservationNumberExistsAsync(
        string reservationNumber,
        CancellationToken ct = default
    ) => await AsNoTracking().AnyAsync(e => e.ReservationNumber == reservationNumber, ct);

    // VEN-11A.1: all three of D-01's capacity-holding states, not just Held. Spelled out as an
    // explicit disjunction rather than a negated-terminal test, because the excluded set includes
    // Draft, Requested and PendingApproval — all non-terminal, none of which hold capacity. See
    // IReservationRepository for why an omission here is a double-allocation defect rather than a
    // missing row.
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

    // IgnoreQueryFilters: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors above would silently see nothing for a real tenant —
    // R-04 / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).
    public async Task<int> TryExpireHeldReservationAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(e =>
                e.Id == reservationId
                && e.TenantId == tenantId
                && e.Status == ReservationStatus.Held
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.Status, ReservationStatus.Expired),
                ct
            );

    // Ambient-filtered on purpose (contrast with TryExpireHeldReservationAsync above): this runs
    // inside a request-scoped command handler, so the tenant fence is the query filter's job, not
    // an explicit predicate of ours. The `Status == from` term is the interlock — it is what makes
    // the transition a compare-and-swap rather than a blind overwrite (VEN-05).
    public async Task<int> TryTransitionStatusAsync(
        Guid reservationId,
        ReservationStatus from,
        ReservationStatus to,
        CancellationToken ct = default
    )
    {
        // Precondition, not policy: this method writes SQL and so bypasses Reservation's own guard
        // entirely — TryTransitionStatusAsync(id, Completed, Draft) would otherwise reverse a
        // terminal reservation without anything objecting. Callers are expected to have asked
        // Reservation.CanTransitionTo first; this only refuses to be the hole in that rule. The
        // decision itself stays in the domain — asked, never restated here — so there is no second
        // copy of the matrix to drift.
        if (!ReservationLifecycle.IsAllowed(from, to))
        {
            throw new InvalidOperationException(
                $"Refusing to persist an illegal reservation transition {from} -> {to} for {reservationId}. "
                    + $"Check {nameof(Entity.CanTransitionTo)} before calling this."
            );
        }

        var affected = await DbSet
            .Where(e => e.Id == reservationId && e.Status == from)
            .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Status, to), ct);

        if (affected > 0)
        {
            // ExecuteUpdate bypasses the change tracker. SQL Server also advances the generated
            // RowVersion, so a later SaveChanges on the already-tracked aggregate would otherwise
            // fail with a false concurrency conflict. Refresh only the token: reloading the full
            // entity would move its tracked Status before callers reapply the domain transition.
            var trackedReservation = Context
                .ChangeTracker.Entries<Entity>()
                .FirstOrDefault(entry => entry.Entity.Id == reservationId);
            if (trackedReservation is not null)
            {
                var rowVersion = await DbSet
                    .AsNoTracking()
                    .Where(entity => entity.Id == reservationId)
                    .Select(entity => entity.RowVersion)
                    .SingleAsync(ct);
                var rowVersionProperty = trackedReservation.Property(entity => entity.RowVersion);
                rowVersionProperty.CurrentValue = rowVersion;
                rowVersionProperty.OriginalValue = rowVersion;
                rowVersionProperty.IsModified = false;
            }
        }

        return affected;
    }

    public async Task<int> TryBindPriceSnapshotAsync(
        Guid reservationId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(e =>
                e.Id == reservationId
                && e.Status == ReservationStatus.Held
                && e.PriceSnapshotId == null
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.PriceSnapshotId, priceSnapshotId),
                ct
            );

    public async Task<int> TryUpdateConfirmedAllocationAsync(
        Guid reservationId,
        Guid expectedResourceId,
        DateTime expectedStartUtc,
        DateTime expectedEndUtc,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(e =>
                e.Id == reservationId
                && e.Status == ReservationStatus.Confirmed
                && e.ResourceId == expectedResourceId
                && e.RequestedStartUtc == expectedStartUtc
                && e.RequestedEndUtc == expectedEndUtc
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(e => e.ResourceId, targetResourceId)
                        .SetProperty(e => e.RequestedStartUtc, targetStartUtc)
                        .SetProperty(e => e.RequestedEndUtc, targetEndUtc),
                ct
            );

    public async Task<int> TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
        Guid reservationId,
        Guid expectedResourceId,
        DateTime expectedStartUtc,
        DateTime expectedEndUtc,
        Guid expectedPriceSnapshotId,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid targetPriceSnapshotId,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(e =>
                e.Id == reservationId
                && e.Status == ReservationStatus.Confirmed
                && e.ResourceId == expectedResourceId
                && e.RequestedStartUtc == expectedStartUtc
                && e.RequestedEndUtc == expectedEndUtc
                && e.PriceSnapshotId == expectedPriceSnapshotId
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(e => e.ResourceId, targetResourceId)
                        .SetProperty(e => e.RequestedStartUtc, targetStartUtc)
                        .SetProperty(e => e.RequestedEndUtc, targetEndUtc)
                        .SetProperty(e => e.PriceSnapshotId, targetPriceSnapshotId),
                ct
            );

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        Guid? customerPartyId = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (resourceId.HasValue)
        {
            query = query.Where(e => e.ResourceId == resourceId.Value);
        }

        if (customerPartyId.HasValue)
        {
            query = query.Where(e => e.CustomerPartyId == customerPartyId.Value);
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
