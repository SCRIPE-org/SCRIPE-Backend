using Core.Application.Scheduling;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Queue, resource-activity, and party-name batching helpers for <see cref="GetVenueOverviewQueryHandler"/>.</summary>
public sealed partial class GetVenueOverviewQueryHandler
{
    private async Task<List<VenueOverviewUpNextItemDto>> BuildUpNextAsync(
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        IReadOnlyDictionary<Guid, SchedulableResource> resourceMap,
        TimeZoneContext zone,
        DateTime asOfUtc,
        Guid tenantId,
        Dictionary<Guid, string?> partyNameCache,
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

        await PreloadPartyNamesAsync(
            tenantId,
            upcomingAllocations.Select(a => a.Reservation.CustomerPartyId),
            partyNameCache,
            ct
        );

        var upNextList = new List<VenueOverviewUpNextItemDto>(upcomingAllocations.Count);
        foreach (var alloc in upcomingAllocations)
        {
            var res = alloc.Reservation;
            var rName = resourceMap.TryGetValue(res.ResourceId, out var resourceObj)
                ? resourceObj.Name
                : $"Resource {res.ResourceId.ToString()[..6]}";

            var customerDisplayName = partyNameCache.TryGetValue(
                res.CustomerPartyId,
                out var cached
            )
                ? cached
                : await GetPartyNameAsync(tenantId, res.CustomerPartyId, partyNameCache, ct);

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
                    StartLocal: zone.ToLocal(res.RequestedStartUtc).ToString("yyyy-MM-ddTHH:mm:ss"),
                    EndLocal: zone.ToLocal(res.RequestedEndUtc).ToString("yyyy-MM-ddTHH:mm:ss")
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
        Dictionary<Guid, string?> partyNameCache,
        CancellationToken ct
    )
    {
        var perResourceSelections = new List<(
            SchedulableResource Resource,
            OperationsCalendarAllocation? ActiveNow,
            OperationsCalendarAllocation? NextUpcoming
        )>(facilityResources.Count);
        var activityPartyIds = new List<Guid>(facilityResources.Count);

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
            var nextUpcoming =
                activeNow == null
                    ? resAllocations
                        .Where(a =>
                            a.Reservation.RequestedStartUtc > asOfUtc
                            && a.Reservation.Status != ReservationStatus.Cancelled
                            && a.Reservation.Status != ReservationStatus.Expired
                        )
                        .OrderBy(a => a.Reservation.RequestedStartUtc)
                        .FirstOrDefault()
                    : null;

            perResourceSelections.Add((res, activeNow, nextUpcoming));
            var selectedPartyId = activeNow?.Reservation.CustomerPartyId
                ?? nextUpcoming?.Reservation.CustomerPartyId
                ?? Guid.Empty;
            if (selectedPartyId != Guid.Empty)
            {
                activityPartyIds.Add(selectedPartyId);
            }
        }

        await PreloadPartyNamesAsync(tenantId, activityPartyIds, partyNameCache, ct);

        var resourceActivityList = new List<VenueOverviewResourceActivityItemDto>(
            facilityResources.Count
        );
        foreach (var (res, activeNow, nextUpcoming) in perResourceSelections)
        {
            var selected = activeNow ?? nextUpcoming;
            if (selected == null)
            {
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
                continue;
            }

            var customerDisplayName = partyNameCache.TryGetValue(
                selected.Reservation.CustomerPartyId,
                out var cachedName
            )
                ? cachedName
                : await GetPartyNameAsync(
                    tenantId,
                    selected.Reservation.CustomerPartyId,
                    partyNameCache,
                    ct
                );

            resourceActivityList.Add(
                new VenueOverviewResourceActivityItemDto(
                    ResourceId: _ids.Encrypt(res.Id),
                    ResourceName: res.Name,
                    FacilityId: encryptedFacilityId,
                    StatusLabel: activeNow != null ? "checkedIn" : "nextBooking",
                    CurrentOrNextEndUtc: selected.Reservation.RequestedEndUtc,
                    CurrentOrNextStartUtc: selected.Reservation.RequestedStartUtc,
                    ActiveReservationId: _ids.Encrypt(selected.Reservation.Id),
                    ReservationNumber: selected.Reservation.ReservationNumber,
                    CustomerDisplayName: customerDisplayName
                )
            );
        }

        return resourceActivityList;
    }

    private async Task PreloadPartyNamesAsync(
        Guid tenantId,
        IEnumerable<Guid> partyIds,
        Dictionary<Guid, string?> partyNameCache,
        CancellationToken ct
    )
    {
        if (_partyReader == null || tenantId == Guid.Empty)
            return;

        var missingIds = partyIds
            .Where(id => id != Guid.Empty && !partyNameCache.ContainsKey(id))
            .Distinct()
            .ToArray();
        if (missingIds.Length == 0)
            return;

        try
        {
            var batched = await _partyReader.GetDisplayNamesByIdsAsync(tenantId, missingIds, ct);
            if (batched is IDictionary<Guid, string>)
            {
                foreach (var partyId in missingIds)
                {
                    partyNameCache[partyId] =
                        batched.TryGetValue(partyId, out var displayName)
                        && !string.IsNullOrWhiteSpace(displayName)
                            ? displayName
                            : null;
                }
            }
        }
        catch
        {
            // Graceful degradation on cross-module customer enrichment
        }
    }

    private async Task<string?> GetPartyNameAsync(
        Guid tenantId,
        Guid partyId,
        Dictionary<Guid, string?> partyNameCache,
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
