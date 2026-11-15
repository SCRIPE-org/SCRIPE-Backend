using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Availability;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>Handler for <see cref="CreateAvailabilityExceptionCommand"/>.</summary>
public sealed class CreateAvailabilityExceptionCommandHandler
    : IRequestHandler<CreateAvailabilityExceptionCommand, Result<string>>
{
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IAvailabilityExceptionRepository _exceptionRepository;
    private readonly IBlackoutRepository _blackoutRepository;
    private readonly IMaintenanceBlockRepository _maintenanceRepository;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAvailabilityExceptionCommandHandler"/>.
    /// </summary>
    public CreateAvailabilityExceptionCommandHandler(
        ISchedulableResourceRepository resourceRepository,
        IAvailabilityExceptionRepository exceptionRepository,
        IBlackoutRepository blackoutRepository,
        IMaintenanceBlockRepository maintenanceRepository,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser,
        VenueOperationalScopeGuard scope
    )
    {
        _resourceRepository = resourceRepository;
        _exceptionRepository = exceptionRepository;
        _blackoutRepository = blackoutRepository;
        _maintenanceRepository = maintenanceRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    /// <summary>
    /// Creates an availability exception for the specified schedulable resource.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateAvailabilityExceptionCommand request,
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

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Error.Validation(ErrorCodes.Required, _l.Required("reason"));
        }

        var tzResult = TimeZoneContext.Create(request.TimeZoneId);
        if (!tzResult.IsSuccess)
        {
            return tzResult.Error;
        }
        var timeZone = tzResult.Value;

        var startUtcResult = timeZone.ToUtc(request.StartLocal);
        if (!startUtcResult.IsSuccess)
        {
            return startUtcResult.Error;
        }

        var endUtcResult = timeZone.ToUtc(request.EndLocal);
        if (!endUtcResult.IsSuccess)
        {
            return endUtcResult.Error;
        }

        var startUtc = startUtcResult.Value;
        var endUtc = endUtcResult.Value;

        if (endUtc <= startUtc)
        {
            return Error.Validation(ErrorCodes.Range, _l["availability.exceptionIntervalInvalid"]);
        }

        // Architecture Map §7: an opening exception can never win over a hard safety closure
        // without an explicit privileged override. This command never grants that override, so a
        // hard block simply rejects the request — the sensitive override path is a separate,
        // more tightly authorized command outside Slice B.
        if (request.Mode == AvailabilityExceptionMode.Open)
        {
            var overlappingBlackouts = await _blackoutRepository.GetOverlappingAsync(
                resourceId.Value,
                startUtc,
                endUtc,
                ct
            );
            var overlappingMaintenance = await _maintenanceRepository.GetOverlappingAsync(
                resourceId.Value,
                startUtc,
                endUtc,
                ct
            );

            var pendingException = new Entity
            {
                Id = Guid.NewGuid(),
                ResourceId = resourceId.Value,
                StartUtc = startUtc,
                EndUtc = endUtc,
                TimeZoneId = request.TimeZoneId,
                Mode = AvailabilityExceptionMode.Open,
                Reason = request.Reason,
                Priority = request.Priority,
            };

            var resolution = AvailabilityPrecedenceResolver.Resolve(
                new TimeInterval(startUtc, endUtc),
                // Layer 1 (base calendar) never runs here — windows is empty — so these local
                // day/time values are unused placeholders; only layers 2-4 matter for this guard.
                DayOfWeek.Sunday,
                TimeOnly.MinValue,
                TimeOnly.MinValue,
                windows: [],
                exceptions: [pendingException],
                blackouts: overlappingBlackouts,
                maintenanceBlocks: overlappingMaintenance,
                privilegedOverride: false
            );

            if (resolution.HardBlockEncountered)
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["availability.hardBlockPresent", new { reason = resolution.Reason }]
                );
            }
        }

        var exception = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ResourceId = resourceId.Value,
            StartUtc = startUtc,
            EndUtc = endUtc,
            TimeZoneId = request.TimeZoneId,
            Mode = request.Mode,
            Reason = request.Reason,
            Priority = request.Priority,
            Source = AvailabilityExceptionSource.Manual,
        };

        await _exceptionRepository.AddAsync(exception, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(exception.Id);
    }
}
