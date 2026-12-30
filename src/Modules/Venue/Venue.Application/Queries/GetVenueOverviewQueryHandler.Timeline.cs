using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Timeline assembly helpers for <see cref="GetVenueOverviewQueryHandler"/>.</summary>
public sealed partial class GetVenueOverviewQueryHandler
{
    private OperationsCalendarResponse BuildTimelineDay(
        DateOnly dateLocal,
        string timeZoneId,
        DateTime fromUtc,
        DateTime toUtc,
        DateTime asOfUtc,
        OperationsCalendarAllocationPage allocationsPage
    )
    {
        var timelineBlocks = allocationsPage
            .Items.Select(item => new OperationsCalendarBlockResponse(
                _ids.Encrypt(item.Reservation.Id),
                item.Reservation.ReservationNumber,
                _ids.Encrypt(item.Reservation.ResourceId),
                item.Reservation.Status,
                item.Reservation.RequestedStartUtc,
                item.Reservation.RequestedEndUtc,
                item.Reservation.Quantity,
                _ids.Encrypt(item.Reservation.CustomerContactId),
                item.HoldExpiresAtUtc
            ))
            .ToList();

        return new OperationsCalendarResponse(
            dateLocal,
            timeZoneId,
            fromUtc,
            toUtc,
            asOfUtc,
            allocationsPage.IsTruncated,
            timelineBlocks
        );
    }

    private List<CalendarResourceDto> BuildTimelineResources(
        IReadOnlyList<SchedulableResource> facilityResources,
        IReadOnlyList<FacilityResourceProfile> profiles,
        string encryptedFacilityId,
        string facilityName,
        string timeZoneId
    )
    {
        var profileMap = profiles.ToDictionary(p => p.Id);
        return facilityResources
            .Select(r =>
            {
                var prof = profileMap.TryGetValue(r.FacilityResourceProfileId, out var p)
                    ? p
                    : null;
                var kindCode = !string.IsNullOrWhiteSpace(prof?.ResourceKindCode)
                    ? prof!.ResourceKindCode
                    : (
                        !string.IsNullOrWhiteSpace(r.NamedUnitLabel) ? r.NamedUnitLabel! : "General"
                    );

                return new CalendarResourceDto(
                    Id: _ids.Encrypt(r.Id),
                    Name: r.Name,
                    ProfileId: _ids.Encrypt(r.FacilityResourceProfileId),
                    ProfileName: prof?.Name ?? string.Empty,
                    FacilityId: encryptedFacilityId,
                    FacilityName: facilityName,
                    ResourceKindCode: kindCode,
                    TimeZoneId: timeZoneId
                );
            })
            .ToList();
    }
}
