using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>Lifecycle CAS transitions partial implementation of <see cref="ReservationRepository"/>.</summary>
public partial class ReservationRepository
{
    // IgnoreQueryFilters: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors above would silently see nothing for a real tenant —
    // R-04 / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).
    /// <inheritdoc />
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
    /// <inheritdoc />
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

    /// <inheritdoc />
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

    /// <inheritdoc />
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

    /// <inheritdoc />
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
}
