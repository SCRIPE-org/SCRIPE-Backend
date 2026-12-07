using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Validation;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handles <see cref="ReplaceAvailabilityCalendarCommand"/> with distributed locking and optimistic concurrency.
/// </summary>
public sealed class ReplaceAvailabilityCalendarCommandHandler
    : IRequestHandler<ReplaceAvailabilityCalendarCommand, Result>
{
    private readonly IAvailabilityCalendarRepository _calendars;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReplaceAvailabilityCalendarCommandHandler"/> class.
    /// </summary>
    public ReplaceAvailabilityCalendarCommandHandler(
        IAvailabilityCalendarRepository calendars,
        ISchedulableResourceRepository resources,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        VenueOperationalScopeGuard scope
    )
    {
        _calendars = calendars;
        _resources = resources;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scope = scope;
    }

    /// <summary>
    /// Replaces the calendar's effective range and recurring weekly windows atomically.
    /// </summary>
    public async Task<Result> Handle(
        ReplaceAvailabilityCalendarCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");

        if (request.RowVersion is { Length: 0 })
        {
            return Error.Validation(ErrorCodes.Range, _l["availability.calendarStale"]);
        }

        var calendarId = _ids.TryDecrypt(request.CalendarId);
        if (!calendarId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("availabilityCalendar"));

        var snapshot = await _calendars.GetByIdWithWindowsAsync(calendarId.Value, ct);
        if (snapshot is null || snapshot.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("availabilityCalendar"));

        if (
            request.RowVersion is { Length: > 0 }
            && snapshot.RowVersion is { Length: > 0 }
            && !snapshot.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["availability.calendarStale"]);
        }

        var scopedResource = await _resources.GetByIdAsync(snapshot.ResourceId, ct);
        if (
            scopedResource is null
            || scopedResource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(scopedResource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("availabilityCalendar"));

        IAsyncDisposable calendarLock;
        try
        {
            calendarLock = await _distributedLock.AcquireAsync(
                $"availability-calendar:{tenantId.Value}:{snapshot.ResourceId}",
                TimeSpan.FromSeconds(15),
                TimeSpan.FromSeconds(5),
                ct
            );
        }
        catch (TimeoutException)
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["availability.calendarBusy"]);
        }

        await using (calendarLock)
        {
            return await _unitOfWork.ExecuteInTransactionAsync<Result>(
                async token =>
                {
                    // This guarded UPDATE is the persistence linearization point. It deliberately runs
                    // before the tracked calendar is loaded so the tracker sees the advanced version;
                    // the transaction rolls the claim back if any validation or child write fails.
                    var advanced = await _calendars.TryAdvanceVersionAsync(
                        calendarId.Value,
                        request.ExpectedVersion,
                        token
                    );
                    if (advanced == 0)
                    {
                        return Error.Conflict(
                            ErrorCodes.ConcurrencyConflict,
                            _l["availability.calendarStale"]
                        );
                    }

                    var calendar = await _calendars.GetByIdWithWindowsForUpdateAsync(
                        calendarId.Value,
                        token
                    );
                    if (calendar is null || calendar.IsDeleted)
                    {
                        return Error.NotFound(
                            ErrorCodes.NotFound,
                            _l.NotFound("availabilityCalendar")
                        );
                    }

                    var resource = await _resources.GetByIdAsync(calendar.ResourceId, token);
                    if (resource is null || resource.IsDeleted)
                    {
                        return Error.NotFound(
                            ErrorCodes.NotFound,
                            _l.NotFound("schedulableResource")
                        );
                    }

                    var validation = AvailabilityCalendarValidation.Validate(
                        request.TimeZoneId,
                        request.EffectiveFrom,
                        request.EffectiveTo,
                        request.Windows,
                        resource.Capacity?.MaxConcurrentUsage,
                        _l
                    );
                    if (!validation.IsSuccess)
                    {
                        return validation.Error;
                    }

                    if (
                        await _calendars.HasOverlappingActiveCalendarAsync(
                            calendar.ResourceId,
                            validation.Value.EffectiveFromUtc,
                            validation.Value.EffectiveToUtc,
                            calendar.Id,
                            token
                        )
                    )
                    {
                        return Error.Conflict(
                            ErrorCodes.OperationConflict,
                            _l["availability.calendarOverlap"]
                        );
                    }

                    calendar.TimeZoneId = request.TimeZoneId;
                    calendar.EffectiveFrom = validation.Value.EffectiveFromUtc;
                    calendar.EffectiveTo = validation.Value.EffectiveToUtc;
                    calendar.Windows.Clear();
                    foreach (var input in validation.Value.NormalizedWindows)
                    {
                        calendar.Windows.Add(
                            new AvailabilityWindow
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tenantId.Value,
                                ResourceId = calendar.ResourceId,
                                AvailabilityCalendarId = calendar.Id,
                                DayOfWeek = input.DayOfWeek,
                                StartLocal = input.StartLocal,
                                EndLocal = input.EndLocal,
                                CapacityOverride = input.CapacityOverride,
                            }
                        );
                    }

                    return Result.Success();
                },
                ct
            );
        }
    }
}
