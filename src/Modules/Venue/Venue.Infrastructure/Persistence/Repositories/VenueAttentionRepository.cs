using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

/// <summary>
/// Read-time union over existing RSB truth. It deliberately creates no alert persistence and
/// never reads a foreign module's data store.
/// </summary>
public sealed class VenueAttentionRepository(VenueDbContext context) : IVenueAttentionRepository
{
    /// <inheritdoc />
    public async Task<VenueAttentionSignalPage> GetPagedAsync(
        IReadOnlyCollection<Guid> accessibleFacilityResourceProfileIds,
        IReadOnlyCollection<VenueAttentionSignalKind> allowedKinds,
        DateTime asOfUtc,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        if (accessibleFacilityResourceProfileIds.Count == 0 || allowedKinds.Count == 0)
        {
            return new VenueAttentionSignalPage([], 0);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var profileIds = accessibleFacilityResourceProfileIds.Distinct().ToArray();
        var resources = context
            .Set<SchedulableResource>()
            .AsNoTracking()
            .Where(resource =>
                !resource.IsDeleted && profileIds.Contains(resource.FacilityResourceProfileId)
            );

        var allowCalendarGap = allowedKinds.Contains(
            VenueAttentionSignalKind.PublishedResourceWithoutUsableBaseCalendar
        );
        var allowBlackoutConflict = allowedKinds.Contains(
            VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation
        );
        var allowMaintenanceConflict = allowedKinds.Contains(
            VenueAttentionSignalKind.HardMaintenanceBlockOverlapsLiveAllocation
        );

        // Keep SQL ordering/paging on scalar columns. Providers cannot always translate a member
        // access over a constructed C# record after a UNION, so map to the public projection only
        // after the bounded page has been read.
        var calendarGaps = resources
            .Where(resource =>
                allowCalendarGap
                && !resource.IsComposite
                && !resource.ArchivedAtUtc.HasValue
                && resource.PublicationStatus == PublicationStatus.Published
                && resource.Capacity != null
                && !context
                    .Set<AvailabilityCalendar>()
                    .Any(calendar =>
                        !calendar.IsDeleted
                        && calendar.ResourceId == resource.Id
                        && calendar.Status == AvailabilityCalendarStatus.Active
                        && calendar.EffectiveFrom <= asOfUtc
                        && (calendar.EffectiveTo == null || calendar.EffectiveTo > asOfUtc)
                        && calendar.Windows.Any()
                    )
            )
            .Select(resource => new
            {
                Kind = VenueAttentionSignalKind.PublishedResourceWithoutUsableBaseCalendar,
                Severity = VenueAttentionSeverity.Warning,
                SeverityOrder = 1,
                ResourceId = resource.Id,
                ResourceName = resource.Name,
                ReservationId = (Guid?)null,
                SourceId = (Guid?)null,
                StartUtc = (DateTime?)null,
                EndUtc = (DateTime?)null,
                OccurredAtUtc = resource.PublishedAtUtc ?? resource.CreatedAt,
            });

        var activeHolds = context
            .Set<BookingHold>()
            .AsNoTracking()
            .Where(hold =>
                !hold.IsDeleted
                && hold.Status == BookingHoldStatus.Active
                && hold.ExpiresAtUtc > asOfUtc
            );
        var liveReservations = context
            .Set<Reservation>()
            .AsNoTracking()
            .Where(reservation =>
                !reservation.IsDeleted
                && (
                    reservation.Status == ReservationStatus.Confirmed
                    || reservation.Status == ReservationStatus.CheckedIn
                    || (
                        reservation.Status == ReservationStatus.Held
                        && activeHolds.Any(hold => hold.ReservationId == reservation.Id)
                    )
                )
            );

        var blackoutConflicts =
            from blackout in context.Set<Blackout>().AsNoTracking()
            join resource in resources on blackout.ResourceId equals resource.Id
            join reservation in liveReservations on resource.Id equals reservation.ResourceId
            where
                allowBlackoutConflict
                && !blackout.IsDeleted
                && blackout.HardBlock
                && blackout.StartUtc < reservation.RequestedEndUtc
                && reservation.RequestedStartUtc < blackout.EndUtc
            select new
            {
                Kind = VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation,
                Severity = VenueAttentionSeverity.High,
                SeverityOrder = 2,
                ResourceId = resource.Id,
                ResourceName = resource.Name,
                ReservationId = (Guid?)reservation.Id,
                SourceId = (Guid?)blackout.Id,
                StartUtc = (DateTime?)blackout.StartUtc,
                EndUtc = (DateTime?)blackout.EndUtc,
                OccurredAtUtc = blackout.StartUtc,
            };

        var maintenanceConflicts =
            from maintenance in context.Set<MaintenanceBlock>().AsNoTracking()
            join resource in resources on maintenance.ResourceId equals resource.Id
            join reservation in liveReservations on resource.Id equals reservation.ResourceId
            where
                allowMaintenanceConflict
                && !maintenance.IsDeleted
                && maintenance.HardBlock
                && maintenance.StartUtc < reservation.RequestedEndUtc
                && reservation.RequestedStartUtc < maintenance.EndUtc
            select new
            {
                Kind = VenueAttentionSignalKind.HardMaintenanceBlockOverlapsLiveAllocation,
                Severity = VenueAttentionSeverity.High,
                SeverityOrder = 2,
                ResourceId = resource.Id,
                ResourceName = resource.Name,
                ReservationId = (Guid?)reservation.Id,
                SourceId = (Guid?)maintenance.Id,
                StartUtc = (DateTime?)maintenance.StartUtc,
                EndUtc = (DateTime?)maintenance.EndUtc,
                OccurredAtUtc = maintenance.StartUtc,
            };

        var signals = calendarGaps.Concat(blackoutConflicts).Concat(maintenanceConflicts);

        var totalCount = await signals.CountAsync(ct);
        var items = await signals
            .OrderByDescending(signal => signal.SeverityOrder)
            .ThenByDescending(signal => signal.OccurredAtUtc)
            .ThenBy(signal => signal.ResourceName)
            .ThenBy(signal => signal.ResourceId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(signal => new VenueAttentionSignalProjection(
                signal.Kind,
                signal.Severity,
                signal.ResourceId,
                signal.ResourceName,
                signal.ReservationId,
                signal.SourceId,
                signal.StartUtc,
                signal.EndUtc,
                signal.OccurredAtUtc
            ))
            .ToListAsync(ct);

        return new VenueAttentionSignalPage(items, totalCount);
    }
}
