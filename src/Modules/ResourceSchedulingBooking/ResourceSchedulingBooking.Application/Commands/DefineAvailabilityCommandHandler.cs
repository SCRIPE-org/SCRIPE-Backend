using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Commands;

using Entity = ResourceSchedulingBooking.Domain.Entities.AvailabilityCalendar;

/// <summary>Handler for DefineAvailabilityCommand.</summary>
public sealed class DefineAvailabilityCommandHandler : IRequestHandler<DefineAvailabilityCommand, Result<string>>
{
    private readonly IAvailabilityCalendarRepository _calendarRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public DefineAvailabilityCommandHandler(
        IAvailabilityCalendarRepository calendarRepository,
        ISchedulableResourceRepository resourceRepository,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _calendarRepository = calendarRepository;
        _resourceRepository = resourceRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(DefineAvailabilityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var resourceId = _idEncryption.TryDecrypt(request.ResourceId);
        if (!resourceId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
        }

        // Same-module lookup — the tenant global query filter already scopes this to the caller's
        // tenant, so a foreign-tenant resource id returns the identical NotFound as a missing one.
        var resource = await _resourceRepository.GetByIdAsync(resourceId.Value, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var tzResult = TimeZoneContext.Create(request.TimeZoneId);
        if (!tzResult.IsSuccess)
        {
            return tzResult.Error;
        }

        if (request.EffectiveTo.HasValue && request.EffectiveTo.Value <= request.EffectiveFrom)
        {
            return Error.Validation(ErrorCodes.Range, _l["availability.effectiveRangeInvalid"]);
        }

        if (request.Windows.Count == 0)
        {
            return Error.Validation(ErrorCodes.Range, _l["availability.windowsRequired"]);
        }

        foreach (var window in request.Windows)
        {
            if (window.StartLocal >= window.EndLocal)
            {
                return Error.Validation(ErrorCodes.Range, _l["availability.windowInvalid"]);
            }
        }

        for (var i = 0; i < request.Windows.Count; i++)
        {
            for (var j = i + 1; j < request.Windows.Count; j++)
            {
                var a = request.Windows[i];
                var b = request.Windows[j];
                if (a.DayOfWeek == b.DayOfWeek && a.StartLocal < b.EndLocal && b.StartLocal < a.EndLocal)
                {
                    return Error.Validation(ErrorCodes.Range, _l["availability.windowOverlap"]);
                }
            }
        }

        // Keeps "the base truth" for a resource unambiguous at any instant — two overlapping
        // Active calendars would make layer 1 of the precedence chain ill-defined.
        if (await _calendarRepository.HasOverlappingActiveCalendarAsync(resourceId.Value, request.EffectiveFrom, request.EffectiveTo, ct))
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["availability.calendarOverlap"]);
        }

        var calendar = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ResourceId = resourceId.Value,
            TimeZoneId = request.TimeZoneId,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Status = AvailabilityCalendarStatus.Active,
        };

        foreach (var window in request.Windows)
        {
            calendar.Windows.Add(new AvailabilityWindow
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ResourceId = resourceId.Value,
                AvailabilityCalendarId = calendar.Id,
                DayOfWeek = window.DayOfWeek,
                StartLocal = window.StartLocal,
                EndLocal = window.EndLocal,
                CapacityOverride = window.CapacityOverride,
            });
        }

        await _calendarRepository.AddAsync(calendar, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(calendar.Id);
    }
}
