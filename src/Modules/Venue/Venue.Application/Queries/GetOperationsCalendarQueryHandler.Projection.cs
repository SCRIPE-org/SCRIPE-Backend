using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Queries;

/// <summary>Calendar, closure, and resource-projection builders for <see cref="GetOperationsCalendarQueryHandler"/>.</summary>
public sealed partial class GetOperationsCalendarQueryHandler
{
    private async Task<IReadOnlyDictionary<Guid, AvailabilityCalendar>> LoadActiveCalendarsAsync(
        IReadOnlyList<Guid> authorizedResourceIds,
        DateTime fromUtc,
        CancellationToken ct
    )
    {
        if (_calendars is null || authorizedResourceIds.Count == 0)
            return new Dictionary<Guid, AvailabilityCalendar>();

        var activeCalendars = await _calendars.GetActiveForResourcesAsync(
            authorizedResourceIds,
            fromUtc,
            ct
        );
        return activeCalendars
            .GroupBy(c => c.ResourceId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.EffectiveFrom).First());
    }

    private async Task<List<OperationsCalendarClosureResponse>> LoadClosuresAsync(
        IReadOnlyList<Guid> authorizedResourceIds,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct
    )
    {
        var closures = new List<OperationsCalendarClosureResponse>();
        if (authorizedResourceIds.Count == 0)
            return closures;

        if (_blackouts is not null)
        {
            var blackouts = await _blackouts.GetOverlappingForResourcesAsync(
                authorizedResourceIds,
                fromUtc,
                toUtc,
                ct
            );
            foreach (var b in blackouts)
            {
                closures.Add(
                    new OperationsCalendarClosureResponse(
                        _ids.Encrypt(b.ResourceId),
                        "Blackout",
                        b.StartUtc,
                        b.EndUtc,
                        b.Reason,
                        b.HardBlock
                    )
                );
            }
        }

        if (_maintenance is not null)
        {
            var maintenanceList = await _maintenance.GetOverlappingForResourcesAsync(
                authorizedResourceIds,
                fromUtc,
                toUtc,
                ct
            );
            foreach (var m in maintenanceList)
            {
                closures.Add(
                    new OperationsCalendarClosureResponse(
                        _ids.Encrypt(m.ResourceId),
                        "Maintenance",
                        m.StartUtc,
                        m.EndUtc,
                        m.Reason,
                        m.HardBlock
                    )
                );
            }
        }

        if (_exceptions is not null)
        {
            var exceptions = await _exceptions.GetOverlappingForResourcesAsync(
                authorizedResourceIds,
                fromUtc,
                toUtc,
                ct
            );
            foreach (var ex in exceptions.Where(e => e.Mode == AvailabilityExceptionMode.Closed))
            {
                closures.Add(
                    new OperationsCalendarClosureResponse(
                        _ids.Encrypt(ex.ResourceId),
                        "ExceptionClosed",
                        ex.StartUtc,
                        ex.EndUtc,
                        ex.Reason,
                        false
                    )
                );
            }
        }

        return closures;
    }

    private List<OperationsCalendarResourceProjection> BuildResourceProjections(
        IReadOnlyList<(Guid Id, SchedulableResource Resource)> authorizedResources,
        IReadOnlyDictionary<Guid, AvailabilityCalendar> calendarByResource
    )
    {
        var resourceProjections = new List<OperationsCalendarResourceProjection>();
        foreach (var (resId, r) in authorizedResources)
        {
            BookingSlotPolicyResponse? slotPolicyDto = null;
            if (r.SlotPolicy is not null)
            {
                slotPolicyDto = new BookingSlotPolicyResponse(
                    r.SlotPolicy.SlotDurationMinutes,
                    r.SlotPolicy.StartIncrementMinutes,
                    r.SlotPolicy.TimeZoneId,
                    r.SlotPolicy.AllowMultiSlot
                );
            }

            var workingWindows = new List<OperationsCalendarWorkingWindowResponse>();
            if (calendarByResource.TryGetValue(resId, out var cal))
            {
                foreach (var w in cal.Windows)
                {
                    workingWindows.Add(
                        new OperationsCalendarWorkingWindowResponse(
                            w.DayOfWeek,
                            w.StartLocal,
                            w.EndLocal,
                            w.CapacityOverride
                        )
                    );
                }
            }

            resourceProjections.Add(
                new OperationsCalendarResourceProjection(
                    _ids.Encrypt(resId),
                    r.Name,
                    slotPolicyDto,
                    workingWindows
                )
            );
        }

        return resourceProjections;
    }
}
