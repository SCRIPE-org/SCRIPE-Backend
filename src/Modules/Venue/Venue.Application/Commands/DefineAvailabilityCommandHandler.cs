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

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

/// <summary>Handler for <see cref="DefineAvailabilityCommand"/>.</summary>
public sealed class DefineAvailabilityCommandHandler
    : IRequestHandler<DefineAvailabilityCommand, Result<string>>
{
    private readonly IAvailabilityCalendarRepository _calendarRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="DefineAvailabilityCommandHandler"/>.
    /// </summary>
    public DefineAvailabilityCommandHandler(
        IAvailabilityCalendarRepository calendarRepository,
        ISchedulableResourceRepository resourceRepository,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        VenueOperationalScopeGuard scope
    )
    {
        _calendarRepository = calendarRepository;
        _resourceRepository = resourceRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scope = scope;
    }

    /// <summary>
    /// Defines an availability calendar and windows for the specified schedulable resource.
    /// </summary>
    public async Task<Result<string>> Handle(
        DefineAvailabilityCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var resourceId = _idEncryption.TryDecrypt(request.ResourceId);
        if (!resourceId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        }

        // Same-module lookup — the tenant global query filter already scopes this to the caller's
        // tenant, so a foreign-tenant resource id returns the identical NotFound as a missing one.
        var resource = await _resourceRepository.GetByIdAsync(resourceId.Value, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }
        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var validation = AvailabilityCalendarValidation.Validate(
            request.TimeZoneId,
            request.EffectiveFrom,
            request.EffectiveTo,
            request.Windows,
            resource.Capacity?.MaxConcurrentUsage,
            _l
        );
        if (!validation.IsSuccess)
            return validation.Error;

        IAsyncDisposable calendarLock;
        try
        {
            calendarLock = await _distributedLock.AcquireAsync(
                $"availability-calendar:{tenantId.Value}:{resourceId.Value}",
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
            if (
                await _calendarRepository.HasOverlappingActiveCalendarAsync(
                    resourceId.Value,
                    validation.Value.EffectiveFromUtc,
                    validation.Value.EffectiveToUtc,
                    ct
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["availability.calendarOverlap"]
                );
            }

            var calendar = new Entity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ResourceId = resourceId.Value,
                TimeZoneId = request.TimeZoneId,
                EffectiveFrom = validation.Value.EffectiveFromUtc,
                EffectiveTo = validation.Value.EffectiveToUtc,
                Status = AvailabilityCalendarStatus.Active,
            };

            foreach (var window in validation.Value.NormalizedWindows)
            {
                calendar.Windows.Add(
                    new AvailabilityWindow
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId.Value,
                        ResourceId = resourceId.Value,
                        AvailabilityCalendarId = calendar.Id,
                        DayOfWeek = window.DayOfWeek,
                        StartLocal = window.StartLocal,
                        EndLocal = window.EndLocal,
                        CapacityOverride = window.CapacityOverride,
                    }
                );
            }

            await _calendarRepository.AddAsync(calendar, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(calendar.Id);
        }
    }
}
