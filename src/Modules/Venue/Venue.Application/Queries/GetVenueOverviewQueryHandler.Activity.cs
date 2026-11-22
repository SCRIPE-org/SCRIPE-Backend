using Core.Application.Scheduling;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Queue, resource-activity, and timeline assembly helpers for <see cref="GetVenueOverviewQueryHandler"/>.</summary>
public sealed partial class GetVenueOverviewQueryHandler
{
    private async Task<List<VenueOverviewUpNextItemDto>> BuildUpNextAsync(
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        IReadOnlyDictionary<Guid, SchedulableResource> resourceMap,
        TimeZoneContext zone,
        DateTime asOfUtc,
        Guid tenantId,
        Dictionary<Guid, string> partyNameCache,
        CancellationToken ct
    )
    {
        var upcomingAllocations = allocations
            .Where(a =>
                a.Reservation.RequestedEndUtc >= asOfUtc
                && a.Reservation.Status != ReservationStatus.Cancelled
                && a.Reservation.Status != ReservationStatus.Expired
            )
            .OrderBy(a => a.Reservation.RequestedStartUtc)
            .Take(8)
            .ToList();

        var upNextList = new List<VenueOverviewUpNextItemDto>(upcomingAllocations.Count);
        foreach (var alloc in upcomingAllocations)
        {
            var res = alloc.Reservation;
            var rName = resourceMap.TryGetValue(res.ResourceId, out var resourceObj)
                ? resourceObj.Name
                : $"Resource {res.ResourceId.ToString()[..6]}";

            var customerDisplayName = await GetPartyNameAsync(
                tenantId,
                res.CustomerPartyId,
                partyNameCache,
                ct
            );
            var startLocal = zone.ToLocal(res.RequestedStartUtc).ToString("yyyy-MM-ddTHH:mm:ss");
            var endLocal = zone.ToLocal(res.RequestedEndUtc).ToString("yyyy-MM-ddTHH:mm:ss");

            upNextList.Add(
                new VenueOverviewUpNextItemDto(
                    ReservationId: _ids.Encrypt(res.Id),
                    ReservationNumber: res.ReservationNumber,
                    ResourceId: _ids.Encrypt(res.ResourceId),
                    ResourceName: rName,
                    CustomerPartyId: res.CustomerPartyId != Guid.Empty
                        ? _ids.Encrypt(res.CustomerPartyId)
                        : null,
                    CustomerDisplayName: customerDisplayName,
                    Status: res.Status.ToString(),
                    StartUtc: res.RequestedStartUtc,
                    EndUtc: res.RequestedEndUtc,
                    StartLocal: startLocal,
                    EndLocal: endLocal
                )
            );
        }

        return upNextList;
    }

    private async Task<List<VenueOverviewResourceActivityItemDto>> BuildResourceActivityAsync(
        IReadOnlyList<SchedulableResource> facilityResources,
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        string encryptedFacilityId,
        DateTime asOfUtc,
        Guid tenantId,
        Dictionary<Guid, string> partyNameCache,
        CancellationToken ct
    )
    {
        var resourceActivityList = new List<VenueOverviewResourceActivityItemDto>(
            facilityResources.Count
        );
        foreach (var res in facilityResources)
        {
            var resAllocations = allocations
                .Where(a => a.Reservation.ResourceId == res.Id)
                .ToList();

            var activeNow = resAllocations.FirstOrDefault(a =>
                a.Reservation.RequestedStartUtc <= asOfUtc
                && a.Reservation.RequestedEndUtc >= asOfUtc
                && (
                    a.Reservation.Status == ReservationStatus.CheckedIn
                    || a.Reservation.Status == ReservationStatus.Confirmed
                )
            );

            if (activeNow != null)
            {
                var customerDisplayName = await GetPartyNameAsync(
                    tenantId,
                    activeNow.Reservation.CustomerPartyId,
                    partyNameCache,
                    ct
                );
                resourceActivityList.Add(
                    new VenueOverviewResourceActivityItemDto(
                        ResourceId: _ids.Encrypt(res.Id),
                        ResourceName: res.Name,
                        FacilityId: encryptedFacilityId,
                        StatusLabel: "checkedIn",
                        CurrentOrNextEndUtc: activeNow.Reservation.RequestedEndUtc,
                        CurrentOrNextStartUtc: activeNow.Reservation.RequestedStartUtc,
                        ActiveReservationId: _ids.Encrypt(activeNow.Reservation.Id),
                        ReservationNumber: activeNow.Reservation.ReservationNumber,
                        CustomerDisplayName: customerDisplayName
                    )
                );
                continue;
            }

            var nextUpcoming = resAllocations
                .Where(a =>
                    a.Reservation.RequestedStartUtc > asOfUtc
                    && a.Reservation.Status != ReservationStatus.Cancelled
                    && a.Reservation.Status != ReservationStatus.Expired
                )
                .OrderBy(a => a.Reservation.RequestedStartUtc)
                .FirstOrDefault();

            if (nextUpcoming != null)
            {
                var customerDisplayName = await GetPartyNameAsync(
                    tenantId,
                    nextUpcoming.Reservation.CustomerPartyId,
                    partyNameCache,
                    ct
                );
                resourceActivityList.Add(
                    new VenueOverviewResourceActivityItemDto(
                        ResourceId: _ids.Encrypt(res.Id),
                        ResourceName: res.Name,
                        FacilityId: encryptedFacilityId,
                        StatusLabel: "nextBooking",
                        CurrentOrNextEndUtc: nextUpcoming.Reservation.RequestedEndUtc,
                        CurrentOrNextStartUtc: nextUpcoming.Reservation.RequestedStartUtc,
                        ActiveReservationId: _ids.Encrypt(nextUpcoming.Reservation.Id),
                        ReservationNumber: nextUpcoming.Reservation.ReservationNumber,
                        CustomerDisplayName: customerDisplayName
                    )
                );
                continue;
            }

            resourceActivityList.Add(
                new VenueOverviewResourceActivityItemDto(
                    ResourceId: _ids.Encrypt(res.Id),
                    ResourceName: res.Name,
                    FacilityId: encryptedFacilityId,
                    StatusLabel: "noActiveBooking",
                    CurrentOrNextEndUtc: null,
                    CurrentOrNextStartUtc: null,
                    ActiveReservationId: null,
                    ReservationNumber: null,
                    CustomerDisplayName: null
                )
            );
        }

        return resourceActivityList;
    }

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
                _ids.Encrypt(item.Reservation.CustomerPartyId),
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

    private async Task<string?> GetPartyNameAsync(
        Guid tenantId,
        Guid partyId,
        Dictionary<Guid, string> partyNameCache,
        CancellationToken ct
    )
    {
        if (partyId == Guid.Empty || _partyReader == null)
            return null;
        if (partyNameCache.TryGetValue(partyId, out var cached))
            return cached;
        try
        {
            var partyResult = await _partyReader.GetByIdAsync(tenantId, partyId, ct);
            if (partyResult.IsSuccess)
            {
                partyNameCache[partyId] = partyResult.Value.DisplayName;
                return partyResult.Value.DisplayName;
            }
        }
        catch
        {
            // Graceful degradation on cross-module customer enrichment
        }
        return null;
    }
}
