using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Facility lookup and KPI/histogram aggregation helpers for <see cref="GetVenueOverviewQueryHandler"/>.</summary>
public sealed partial class GetVenueOverviewQueryHandler
{
    private async Task<Result<Facility?>> ResolveFacilityAsync(
        string? requestedFacilityId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(requestedFacilityId))
        {
            var facilityGuid = _ids.TryDecrypt(requestedFacilityId);
            if (!facilityGuid.HasValue && Guid.TryParse(requestedFacilityId, out var parsedGuid))
            {
                facilityGuid = parsedGuid;
            }

            if (!facilityGuid.HasValue || facilityGuid.Value == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("facility") }]
                );
            }

            var entity = await _facilities.GetByIdAsync(facilityGuid.Value, ct);
            if (entity == null || entity.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
            }

            var scopeResult = await _facilityScope.EnsureCanAccessAsync(entity, ct);
            return scopeResult.IsSuccess ? entity : scopeResult.Error;
        }

        var pagedFacilities = await _facilities.GetPagedAsync(1, 20, ct: ct);
        foreach (var candidate in pagedFacilities.Items)
        {
            if (
                !candidate.IsDeleted
                && (await _facilityScope.EnsureCanAccessAsync(candidate, ct)).IsSuccess
            )
            {
                return candidate;
            }
        }

        return (Facility?)null;
    }

    private static VenueOverviewKpiDto DeriveKpis(
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        DateTime asOfUtc
    )
    {
        var todayReservationsCount = allocations.Count;
        var todayReservationsConfirmedCount = allocations.Count(a =>
            a.Reservation.Status == ReservationStatus.Confirmed
        );
        var todayReservationsCheckedInCount = allocations.Count(a =>
            a.Reservation.Status == ReservationStatus.CheckedIn
        );
        var heldBlocks = allocations
            .Where(a => a.Reservation.Status == ReservationStatus.Held)
            .ToList();
        var activeHoldsCount = heldBlocks.Count;
        var nearestHoldExpiryUtc = heldBlocks
            .Where(h => h.HoldExpiresAtUtc.HasValue)
            .OrderBy(h => h.HoldExpiresAtUtc)
            .FirstOrDefault()
            ?.HoldExpiresAtUtc;

        var checkedInNowCount = allocations.Count(a =>
            (
                a.Reservation.Status == ReservationStatus.CheckedIn
                || a.Reservation.Status == ReservationStatus.Confirmed
            )
            && a.Reservation.RequestedStartUtc <= asOfUtc
            && a.Reservation.RequestedEndUtc >= asOfUtc
        );

        var activeResourcesCount = allocations
            .Select(a => a.Reservation.ResourceId)
            .Distinct()
            .Count();

        return new VenueOverviewKpiDto(
            TodayReservationsCount: todayReservationsCount,
            TodayReservationsConfirmedCount: todayReservationsConfirmedCount,
            TodayReservationsCheckedInCount: todayReservationsCheckedInCount,
            ActiveHoldsCount: activeHoldsCount,
            NearestHoldExpiryUtc: nearestHoldExpiryUtc,
            CheckedInNowCount: checkedInNowCount,
            ActiveResourcesCount: activeResourcesCount
        );
    }

    private static VenueOverviewHourlyLoadBucketDto[] DeriveHourlyLoad(
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        TimeZoneContext zone
    )
    {
        var hourlyLoadList = new VenueOverviewHourlyLoadBucketDto[24];
        for (var h = 0; h < 24; h++)
        {
            var held = 0;
            var confirmed = 0;
            var checkedIn = 0;
            var completed = 0;
            var other = 0;

            foreach (var alloc in allocations)
            {
                var localStart = zone.ToLocal(alloc.Reservation.RequestedStartUtc);
                if (localStart.Hour == h)
                {
                    switch (alloc.Reservation.Status)
                    {
                        case ReservationStatus.Held:
                            held++;
                            break;
                        case ReservationStatus.Confirmed:
                            confirmed++;
                            break;
                        case ReservationStatus.CheckedIn:
                            checkedIn++;
                            break;
                        case ReservationStatus.Completed:
                            completed++;
                            break;
                        default:
                            other++;
                            break;
                    }
                }
            }

            var total = held + confirmed + checkedIn + completed + other;
            hourlyLoadList[h] = new VenueOverviewHourlyLoadBucketDto(
                Hour: h,
                Label: $"{h:D2}:00",
                Held: held,
                Confirmed: confirmed,
                CheckedIn: checkedIn,
                Completed: completed,
                Other: other,
                Total: total
            );
        }

        return hourlyLoadList;
    }

    private static List<VenueOverviewAtAGlanceItemDto> DeriveAtAGlance(
        IReadOnlyList<OperationsCalendarAllocation> allocations
    ) =>
        TrackedStatuses
            .Select(st =>
            {
                var count = allocations.Count(a => a.Reservation.Status.ToString() == st);
                return new VenueOverviewAtAGlanceItemDto(st, count);
            })
            .ToList();

    private static VenueOverviewDto CreateEmptyOverview(
        string facilityId,
        string facilityName,
        string timeZoneId,
        DateTime asOfUtc,
        string localDate
    )
    {
        var emptyHourlyBuckets = Enumerable
            .Range(0, 24)
            .Select(h => new VenueOverviewHourlyLoadBucketDto(
                Hour: h,
                Label: $"{h:D2}:00",
                Held: 0,
                Confirmed: 0,
                CheckedIn: 0,
                Completed: 0,
                Other: 0,
                Total: 0
            ))
            .ToList();

        var emptyAtAGlance = TrackedStatuses
            .Select(st => new VenueOverviewAtAGlanceItemDto(st, 0))
            .ToList();

        return new VenueOverviewDto(
            Stage: "empty",
            FacilityId: facilityId,
            FacilityName: facilityName,
            TimeZoneId: timeZoneId,
            AsOfUtc: asOfUtc,
            LocalDate: localDate,
            Kpis: new VenueOverviewKpiDto(0, 0, 0, 0, null, 0, 0),
            HourlyLoad: emptyHourlyBuckets,
            AtAGlance: emptyAtAGlance,
            UpNext: Array.Empty<VenueOverviewUpNextItemDto>(),
            ResourceActivity: Array.Empty<VenueOverviewResourceActivityItemDto>(),
            RecentActivityDeferred: true,
            Error: false,
            TimelineDay: null,
            TimelineResources: Array.Empty<CalendarResourceDto>()
        );
    }
}
