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
/// Builds the bounded operator day-calendar projection over RSB-owned reservations, calendars,
/// blackouts, maintenance blocks, and availability exceptions.
/// </summary>
public sealed partial class GetOperationsCalendarQueryHandler
    : IRequestHandler<GetOperationsCalendarQuery, Result<OperationsCalendarResponse>>
{
    /// <summary>Maximum distinct schedulable resources accepted per calendar query.</summary>
    public const int MaxResources = 50;

    /// <summary>Maximum reservation allocation blocks returned per calendar query.</summary>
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

    /// <summary>Initializes a new instance of <see cref="GetOperationsCalendarQueryHandler"/>.</summary>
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

    /// <summary>Executes the operations calendar read for the specified local date and resource IDs.</summary>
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
        var candidatePairs = new List<(Guid Id, SchedulableResource Resource)>(resourceIds.Count);
        foreach (var resourceId in resourceIds)
        {
            if (!resourceMap.TryGetValue(resourceId, out var resource))
            {
                resource = await _resources.GetByIdAsync(resourceId, ct);
            }
            if (resource is not null && !resource.IsDeleted)
            {
                candidatePairs.Add((resourceId, resource));
            }
        }

        var authorizedList = await _scope.FilterAccessibleResourcesAsync(
            candidatePairs.Select(p => p.Resource).ToList(),
            ct
        );
        var authorizedSet = new HashSet<SchedulableResource>(
            authorizedList,
            ReferenceEqualityComparer.Instance
        );
        var authorizedResources = candidatePairs
            .Where(pair => authorizedSet.Contains(pair.Resource))
            .ToList();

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
                _ids.Encrypt(item.Reservation.CustomerContactId),
                item.HoldExpiresAtUtc
            ))
            .ToList();

        var calendarByResource = await LoadActiveCalendarsAsync(
            authorizedResourceIds,
            fromResult.Value,
            ct
        );
        var closures = await LoadClosuresAsync(
            authorizedResourceIds,
            fromResult.Value,
            toResult.Value,
            ct
        );
        var resourceProjections = BuildResourceProjections(authorizedResources, calendarByResource);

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
