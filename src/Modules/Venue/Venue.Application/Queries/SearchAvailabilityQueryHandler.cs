using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Availability;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Represents the SearchAvailabilityQueryHandler type.
/// </summary>
public sealed class SearchAvailabilityQueryHandler
    : IRequestHandler<SearchAvailabilityQuery, Result<AvailabilitySearchResponse>>
{
    private readonly ISchedulableResourceRepository _resources;
    private readonly IAvailabilityCalendarRepository _calendars;
    private readonly IReservationRepository _reservations;
    private readonly IAvailabilityDecisionResolver _resolver;
    private readonly IIdEncryptionService _ids;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="SearchAvailabilityQueryHandler"/>.
    /// </summary>
    public SearchAvailabilityQueryHandler(
        ISchedulableResourceRepository resources,
        IAvailabilityCalendarRepository calendars,
        IReservationRepository reservations,
        IAvailabilityDecisionResolver resolver,
        IIdEncryptionService ids,
        ICurrentUser currentUser,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
    )
    {
        _resources = resources;
        _calendars = calendars;
        _reservations = reservations;
        _resolver = resolver;
        _ids = ids;
        _currentUser = currentUser;
        _l = localizer;
        _scope = scope;
        _slotPolicyValidator = slotPolicyValidator;
    }

    /// <summary>
    /// Resolves availability decisions and slot capacity for a resource within a local time window.
    /// </summary>
    public async Task<Result<AvailabilitySearchResponse>> Handle(
        SearchAvailabilityQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.EffectiveTenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");

        var resourceId = _ids.TryDecrypt(request.ResourceId);
        if (!resourceId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));

        if (request.Quantity < 1)
            return Error.Validation(ErrorCodes.Range, _l["availability.quantityInvalid"]);

        var tzResult = TimeZoneContext.Create(request.TimeZoneId);
        if (!tzResult.IsSuccess)
            return tzResult.Error;
        var startResult = tzResult.Value.ToUtc(request.StartLocal);
        if (!startResult.IsSuccess)
            return startResult.Error;
        var endResult = tzResult.Value.ToUtc(request.EndLocal);
        if (!endResult.IsSuccess)
            return endResult.Error;
        if (endResult.Value <= startResult.Value)
            return Error.Validation(ErrorCodes.Range, _l["availability.searchIntervalInvalid"]);
        if (endResult.Value - startResult.Value > TimeSpan.FromHours(24))
            return Error.Validation(ErrorCodes.Range, _l["availability.searchIntervalTooLong"]);

        var resource = await _resources.GetByIdAsync(resourceId.Value, ct);
        if (resource is null || resource.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;
        if (
            resource.ArchivedAtUtc.HasValue
            || resource.IsComposite
            || resource.PublicationStatus != PublicationStatus.Published
            || resource.Capacity is null
        )
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["availability.resourceNotSearchable"]
            );

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                startResult.Value,
                endResult.Value,
                ct
            );
            if (!slotValidation.IsSuccess)
                return slotValidation.Error;
        }

        var calendar = await _calendars.GetActiveForResourceAsync(
            resource.Id,
            startResult.Value,
            ct
        );
        if (
            calendar is not null
            && !string.Equals(calendar.TimeZoneId, request.TimeZoneId, StringComparison.Ordinal)
        )
            return Error.Validation(
                ErrorCodes.InvalidTimezone,
                _l["availability.timeZoneMismatch"]
            );

        var interval = new TimeInterval(startResult.Value, endResult.Value);
        var resolutionResult = await _resolver.ResolveDecisionAsync(resource.Id, interval, ct);
        if (!resolutionResult.IsSuccess)
            return resolutionResult.Error;

        var allocations = await _reservations.GetActiveAllocationsOverlappingAsync(
            resource.Id,
            interval.StartUtc,
            interval.EndUtc,
            ct
        );
        var consumed = allocations.Sum(r => r.Quantity);
        var maximum = resource.Capacity.MaxConcurrentUsage;
        var remaining = Math.Max(0, maximum - consumed);
        var isAvailable =
            resolutionResult.Value.Decision == AvailabilityDecision.Open
            && remaining >= request.Quantity;
        var reasonCode =
            resolutionResult.Value.Decision == AvailabilityDecision.Closed
                ? resolutionResult.Value.DecidingLayer switch
                {
                    AvailabilitySourceLayer.Exception => "availability.exceptionClosed",
                    AvailabilitySourceLayer.Blackout => "availability.blackout",
                    AvailabilitySourceLayer.Maintenance => "availability.maintenance",
                    _ => "availability.baseClosed",
                }
            : remaining < request.Quantity ? "availability.capacityInsufficient"
            : "availability.available";

        return Result.Success(
            new AvailabilitySearchResponse(
                request.ResourceId,
                resource.Name,
                request.TimeZoneId,
                interval.StartUtc,
                interval.EndUtc,
                request.Quantity,
                isAvailable,
                resolutionResult.Value.DecidingLayer,
                reasonCode,
                resolutionResult.Value.Reason,
                maximum,
                consumed,
                remaining,
                DateTime.UtcNow
            )
        );
    }
}
