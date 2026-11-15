using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>Handler for <see cref="CreateSchedulableResourceCommand"/>.</summary>
public sealed class CreateSchedulableResourceCommandHandler
    : IRequestHandler<CreateSchedulableResourceCommand, Result<string>>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateSchedulableResourceCommandHandler"/>.
    /// </summary>
    public CreateSchedulableResourceCommandHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        IFacilityResourceProfileReader profileReader,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _profileReader = profileReader;
        _featureChecker = featureChecker;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scope = scope;
    }

    /// <summary>
    /// Creates a new schedulable resource in draft state and returns its encrypted identifier.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateSchedulableResourceCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var profileId = _idEncryption.TryDecrypt(request.FacilityResourceProfileId);
        if (!profileId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("facilityResourceProfile") }]
            );
        }

        // Fail closed (D-25): a foreign or non-existent profile returns the identical NotFound.
        var profileResult = await _profileReader.GetByIdAsync(tenantId.Value, profileId.Value, ct);
        if (!profileResult.IsSuccess)
        {
            return profileResult.Error;
        }

        var scopeResult = await _scope.EnsureCanAccessFacilityProfileAsync(
            tenantId.Value,
            profileId.Value,
            ct
        );
        if (!scopeResult.IsSuccess)
            return Result.Failure<string>(scopeResult.Error);

        // The quota check-then-insert was a TOCTOU race: two concurrent requests could both
        // read a count under the limit before either committed, silently exceeding
        // Venue.MaxBookableResources with no error to either caller. A per-tenant distributed
        // lock serializes the whole check-then-insert critical section, mirroring the identical
        // fix in CreateFacilityCommandHandler.
        IAsyncDisposable? quotaLock;
        try
        {
            quotaLock = await _distributedLock.AcquireAsync(
                $"resource-quota:{tenantId.Value}",
                expiry: TimeSpan.FromSeconds(10),
                waitTimeout: TimeSpan.FromSeconds(5),
                ct
            );
        }
        catch (TimeoutException)
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                _l["schedulableResource.quotaCheckBusy"]
            );
        }

        await using (quotaLock)
        {
            var maxResources = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Venue.MaxBookableResources",
                ct
            );
            if (maxResources >= 0)
            {
                var currentCount = await _repository.CountForTenantAsync(ct);
                if (currentCount >= maxResources)
                {
                    return Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        _l["schedulableResource.quotaExceeded"]
                    );
                }
            }

            if (await _repository.NameExistsAsync(request.Name, null, ct))
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l.AlreadyExists("schedulableResource")
                );
            }

            // A brand-new resource can never be its own ancestor — nothing can reference an id that
            // doesn't exist yet — so the composition-cycle guard only applies on reparenting an
            // EXISTING resource (see UpdateSchedulableResourceCommandHandler).
            Guid? parentId = null;
            if (!string.IsNullOrWhiteSpace(request.ParentSchedulableResourceId))
            {
                parentId = _idEncryption.TryDecrypt(request.ParentSchedulableResourceId);
                if (!parentId.HasValue)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
                    );
                }

                var parent = await _repository.GetByIdAsync(parentId.Value, ct);
                if (parent == null || parent.IsDeleted)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
                }
                var parentScope = await _scope.EnsureCanAccessAsync(parent, ct);
                if (!parentScope.IsSuccess)
                    return Result.Failure<string>(parentScope.Error);
            }

            CapacityPolicy? capacity = null;
            if (!request.IsComposite)
            {
                if (request.MaxConcurrentUsage < 1 || request.UnitCount < 1)
                {
                    return Error.Validation(
                        ErrorCodes.Range,
                        _l["publicationChecklist.capacityPolicyInvalid"]
                    );
                }

                capacity = new CapacityPolicy
                {
                    AllocationMode = request.AllocationMode,
                    MaxConcurrentUsage = request.MaxConcurrentUsage,
                    OverbookingAllowed = false,
                };
            }

            BookingSlotPolicy? slotPolicy = null;
            if (request.SlotPolicy is not null)
            {
                if (
                    request.SlotPolicy.SlotDurationMinutes <= 0
                    || request.SlotPolicy.StartIncrementMinutes <= 0
                )
                {
                    return Error.Validation(ErrorCodes.Range, _l["booking.slotPolicyInvalid"]);
                }
                if (!string.IsNullOrWhiteSpace(request.SlotPolicy.TimeZoneId))
                {
                    var tz = Core.Application.Scheduling.TimeZoneContext.Create(
                        request.SlotPolicy.TimeZoneId
                    );
                    if (!tz.IsSuccess)
                        return tz.Error;
                }
                slotPolicy = new BookingSlotPolicy
                {
                    SlotDurationMinutes = request.SlotPolicy.SlotDurationMinutes,
                    StartIncrementMinutes = request.SlotPolicy.StartIncrementMinutes,
                    TimeZoneId = request.SlotPolicy.TimeZoneId,
                    AllowMultiSlot = request.SlotPolicy.AllowMultiSlot,
                };
            }

            var entity = new Entity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                FacilityResourceProfileId = profileId.Value,
                Name = request.Name,
                Description = request.Description,
                ParentSchedulableResourceId = parentId,
                IsComposite = request.IsComposite,
                NamedUnitLabel = request.NamedUnitLabel,
                UnitCount = request.IsComposite ? 0 : request.UnitCount,
                Capacity = capacity,
                SlotPolicy = slotPolicy,
                PublicationStatus = PublicationStatus.Draft,
                IsActive = true,
                ImageUrl = request.ImageUrl,
                PhotoMetadata = request.PhotoMetadata,
            };

            await _repository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(entity.Id);
        }
    }
}
