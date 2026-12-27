using Core.Application.Scheduling;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Queue, resource-activity, and contact-name batching helpers for <see cref="GetVenueOverviewQueryHandler"/>.</summary>
public sealed partial class GetVenueOverviewQueryHandler
{
    private async Task<List<VenueOverviewUpNextItemDto>> BuildUpNextAsync(
        IReadOnlyList<OperationsCalendarAllocation> allocations,
        IReadOnlyDictionary<Guid, SchedulableResource> resourceMap,
        TimeZoneContext zone,
        DateTime asOfUtc,
        Guid tenantId,
        Dictionary<Guid, string?> contactNameCache,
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

        await PreloadContactNamesAsync(
            tenantId,
            upcomingAllocations.Select(a => a.Reservation.CustomerContactId),
            contactNameCache,
            ct
        );

        var upNextList = new List<VenueOverviewUpNextItemDto>(upcomingAllocations.Count);
        foreach (var alloc in upcomingAllocations)
        {
            var res = alloc.Reservation;
            var rName = resourceMap.TryGetValue(res.ResourceId, out var resourceObj)
                ? resourceObj.Name
                : $"Resource {res.ResourceId.ToString()[..6]}";

            var customerDisplayName = contactNameCache.TryGetValue(
                res.CustomerContactId,
                out var cached
            )
                ? cached
                : await GetContactNameAsync(tenantId, res.CustomerContactId, contactNameCache, ct);

            upNextList.Add(
                new VenueOverviewUpNextItemDto(
                    ReservationId: _ids.Encrypt(res.Id),
                    ReservationNumber: res.ReservationNumber,
                    ResourceId: _ids.Encrypt(res.ResourceId),
                    ResourceName: rName,
                    CustomerContactId: res.CustomerContactId != Guid.Empty
                        ? _ids.Encrypt(res.CustomerContactId)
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
        Dictionary<Guid, string?> contactNameCache,
        CancellationToken ct
    )
    {
        var perResourceSelections = new List<(
            SchedulableResource Resource,
            OperationsCalendarAllocation? ActiveNow,
            OperationsCalendarAllocation? NextUpcoming
        )>(facilityResources.Count);
        var activityContactIds = new List<Guid>(facilityResources.Count);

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
            var selectedContactId = activeNow?.Reservation.CustomerContactId
                ?? nextUpcoming?.Reservation.CustomerContactId
                ?? Guid.Empty;
            if (selectedContactId != Guid.Empty)
            {
                activityContactIds.Add(selectedContactId);
            }
        }

        await PreloadContactNamesAsync(tenantId, activityContactIds, contactNameCache, ct);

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

            var customerDisplayName = contactNameCache.TryGetValue(
                selected.Reservation.CustomerContactId,
                out var cachedName
            )
                ? cachedName
                : await GetContactNameAsync(
                    tenantId,
                    selected.Reservation.CustomerContactId,
                    contactNameCache,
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

    private async Task PreloadContactNamesAsync(
        Guid tenantId,
        IEnumerable<Guid> contactIds,
        Dictionary<Guid, string?> contactNameCache,
        CancellationToken ct
    )
    {
        if (_contactReader == null || tenantId == Guid.Empty)
            return;

        var missingIds = contactIds
            .Where(id => id != Guid.Empty && !contactNameCache.ContainsKey(id))
            .Distinct()
            .ToArray();
        if (missingIds.Length == 0)
            return;

        try
        {
            var batched = await _contactReader.GetDisplayNamesByIdsAsync(tenantId, missingIds, ct);
            if (batched is IDictionary<Guid, string>)
            {
                foreach (var contactId in missingIds)
                {
                    contactNameCache[contactId] =
                        batched.TryGetValue(contactId, out var displayName)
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

    private async Task<string?> GetContactNameAsync(
        Guid tenantId,
        Guid contactId,
        Dictionary<Guid, string?> contactNameCache,
        CancellationToken ct
    )
    {
        if (contactId == Guid.Empty || _contactReader == null)
            return null;
        if (contactNameCache.TryGetValue(contactId, out var cached))
            return cached;
        try
        {
            var contactResult = await _contactReader.GetByIdAsync(tenantId, contactId, ct);
            if (contactResult.IsSuccess)
            {
                contactNameCache[contactId] = contactResult.Value.DisplayName;
                return contactResult.Value.DisplayName;
            }
        }
        catch
        {
            // Graceful degradation on cross-module customer enrichment
        }
        return null;
    }
}
