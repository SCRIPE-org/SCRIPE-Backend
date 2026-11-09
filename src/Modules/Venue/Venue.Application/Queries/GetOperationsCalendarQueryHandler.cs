using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Represents the GetOperationsCalendarQueryHandler type.
/// </summary>
public sealed class GetOperationsCalendarQueryHandler
    : IRequestHandler<GetOperationsCalendarQuery, Result<OperationsCalendarResponse>>
{
    public const int MaxResources = 50;
    public const int MaxBlocks = 500;

    private readonly IReservationRepository _reservations;
    private readonly IIdEncryptionService _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IAvailabilityCalendarRepository? _calendars;
    private readonly IBlackoutRepository? _blackouts;
    private readonly IMaintenanceBlockRepository? _maintenance;
    private readonly IAvailabilityExceptionRepository? _exceptions;

    public GetOperationsCalendarQueryHandler(
        IReservationRepository reservations,
        IIdEncryptionService ids,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope,
        IAvailabilityCalendarRepository? calendars = null,
        IBlackoutRepository? blackouts = null,
        IMaintenanceBlockRepository? maintenance = null,
        IAvailabilityExceptionRepository? exceptions = null
    )
    {
        _reservations = reservations;
        _ids = ids;
        _currentUser = currentUser;
        _clock = clock;
        _l = localizer;
        _resources = resources;
        _scope = scope;
        _calendars = calendars;
        _blackouts = blackouts;
        _maintenance = maintenance;
        _exceptions = exceptions;
    }

    public async Task<Result<OperationsCalendarResponse>> Handle(
        GetOperationsCalendarQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.EffectiveTenantId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["operationsCalendar.tenantRequired"]
            );
        if (!request.DateLocal.HasValue)
            return Error.Validation(ErrorCodes.Required, _l["operationsCalendar.dateRequired"]);

        var publicResourceIds = request
            .ResourceIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (publicResourceIds.Length is < 1 or > MaxResources)
            return Error.Validation(ErrorCodes.Range, _l["operationsCalendar.resourceBounds"]);

        var resourceIds = new List<Guid>(publicResourceIds.Length);
        foreach (var publicId in publicResourceIds)
        {
            var resourceId = _ids.TryDecrypt(publicId);
            if (!resourceId.HasValue || resourceId.Value == Guid.Empty)
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["operationsCalendar.resourceInvalid"]
                );
            resourceIds.Add(resourceId.Value);
        }

        // Discovery input is advisory: independently resolve every supplied resource through
        // the same direct scope guard. Batch read avoids N+1 database queries.
        var fetchedResources = await _resources.GetByIdsAsync(resourceIds, ct);
        var resourceMap = fetchedResources.ToDictionary(r => r.Id);
        var authorizedResources = new List<(Guid Id, SchedulableResource Resource)>();
        foreach (var resourceId in resourceIds)
        {
            if (!resourceMap.TryGetValue(resourceId, out var resource))
            {
                resource = await _resources.GetByIdAsync(resourceId, ct);
            }
            if (
                resource is not null
                && !resource.IsDeleted
                && (await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
            )
            {
                authorizedResources.Add((resourceId, resource));
            }
        }

        var authorizedResourceIds = authorizedResources.Select(r => r.Id).ToList();

        var zoneResult = TimeZoneContext.Create(request.TimeZoneId);
        if (!zoneResult.IsSuccess)
            return zoneResult.Error;
        var fromResult = zoneResult.Value.ToUtcStartOfLocalDate(request.DateLocal.Value);
        if (!fromResult.IsSuccess)
            return fromResult.Error;
        var toResult = zoneResult.Value.ToUtcStartOfLocalDate(request.DateLocal.Value.AddDays(1));
        if (!toResult.IsSuccess)
            return toResult.Error;

        var asOfUtc = _clock.UtcNow;
        var page = await _reservations.GetOperationsCalendarAllocationsAsync(
            authorizedResourceIds,
            fromResult.Value,
            toResult.Value,
            asOfUtc,
            MaxBlocks,
            ct
        );
        var blocks = page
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

        // Batch-load active calendars for authorized resources (O(1) database queries)
        IReadOnlyDictionary<Guid, AvailabilityCalendar> calendarByResource =
            new Dictionary<Guid, AvailabilityCalendar>();
        if (_calendars is not null && authorizedResourceIds.Count > 0)
        {
            var activeCalendars = await _calendars.GetActiveForResourcesAsync(
                authorizedResourceIds,
                fromResult.Value,
                ct
            );
            calendarByResource = activeCalendars
                .GroupBy(c => c.ResourceId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.EffectiveFrom).First());
        }

        // Batch-load closures (blackouts, maintenance, exceptions) (O(1) database queries)
        var closures = new List<OperationsCalendarClosureResponse>();
        if (authorizedResourceIds.Count > 0)
        {
            if (_blackouts is not null)
            {
                var blackouts = await _blackouts.GetOverlappingForResourcesAsync(
                    authorizedResourceIds,
                    fromResult.Value,
                    toResult.Value,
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
                    fromResult.Value,
                    toResult.Value,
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
                    fromResult.Value,
                    toResult.Value,
                    ct
                );
                foreach (
                    var ex in exceptions.Where(e => e.Mode == AvailabilityExceptionMode.Closed)
                )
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
        }

        // Authoritative resource projection with slot policy and working windows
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

        return Result.Success(
            new OperationsCalendarResponse(
                request.DateLocal.Value,
                request.TimeZoneId,
                fromResult.Value,
                toResult.Value,
                asOfUtc,
                page.IsTruncated,
                blocks,
                resourceProjections,
                closures
            )
        );
    }
}
