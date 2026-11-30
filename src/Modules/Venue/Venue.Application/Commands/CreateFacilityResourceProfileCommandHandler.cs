using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Contracts;
using Venue.Application.Validation;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.FacilityResourceProfile;

/// <summary>Handler for <see cref="CreateFacilityResourceProfileCommand"/>.</summary>
public sealed class CreateFacilityResourceProfileCommandHandler
    : IRequestHandler<CreateFacilityResourceProfileCommand, Result<string>>
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly FacilityOperationalScopeGuard _scopeGuard;
    private readonly IVenueSportsContract? _sportsContract;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateFacilityResourceProfileCommandHandler"/>.
    /// </summary>
    public CreateFacilityResourceProfileCommandHandler(
        IFacilityResourceProfileRepository repository,
        IFacilityRepository facilityRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        FacilityOperationalScopeGuard scopeGuard,
        IVenueSportsContract? sportsContract = null
    )
    {
        _repository = repository;
        _facilityRepository = facilityRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scopeGuard = scopeGuard;
        _sportsContract = sportsContract;
    }

    /// <summary>
    /// Creates a facility resource profile under the specified facility and returns its encrypted identifier.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateFacilityResourceProfileCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var facilityId = _idEncryption.TryDecrypt(request.FacilityId);
        if (!facilityId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("facility") }]
            );
        }

        var facility = await _facilityRepository.GetByIdAsync(facilityId.Value, ct);
        if (facility == null || facility.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(facility, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        // Validate the payload before taking the lock — no reason to hold a distributed lock
        // across avoidable work when the request is already invalid.
        var policyResult = FacilityResourceProfileValidation.BuildOperatingPolicy(
            request.TimeZoneId,
            request.Days,
            request.OpensAt,
            request.ClosesAt,
            request.SetupBufferMinutes,
            request.CleanupBufferMinutes,
            _l
        );
        if (!policyResult.IsSuccess)
        {
            return policyResult.Error;
        }

        var usageTypesResult = FacilityResourceProfileValidation.BuildUsageTypes(
            request.UsageTypes,
            _l,
            _idEncryption
        );
        if (!usageTypesResult.IsSuccess)
        {
            return usageTypesResult.Error;
        }

        var sportValidation = await FacilityResourceProfileValidation.ValidateUsageTypeSportsAsync(
            usageTypesResult.Value,
            _sportsContract,
            _l,
            ct
        );
        if (!sportValidation.IsSuccess)
        {
            return sportValidation.Error;
        }

        // True-concurrent duplicate-Code creation was an uncaught-500 path: two simultaneous
        // requests could both pass CodeExistsAsync before either committed, then race at the
        // DB's (FacilityId, Code) unique index and throw an unhandled DbUpdateException (commands
        // never pass through DomainExceptionHandler). A per-facility distributed lock serializes
        // the whole check-then-insert critical section, mirroring the identical fix in
        // CreateFacilityCommandHandler.
        IAsyncDisposable? codeLock;
        try
        {
            codeLock = await _distributedLock.AcquireAsync(
                $"facility-resource-profile-code:{facilityId.Value}",
                expiry: TimeSpan.FromSeconds(10),
                waitTimeout: TimeSpan.FromSeconds(5),
                ct
            );
        }
        catch (TimeoutException)
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                _l["facilityResourceProfile.codeCheckBusy"]
            );
        }

        await using (codeLock)
        {
            if (await _repository.CodeExistsAsync(facilityId.Value, request.Code, null, ct))
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l.AlreadyExists("facilityResourceProfile")
                );
            }

            var entity = new Entity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                FacilityId = facilityId.Value,
                Code = request.Code,
                Name = request.Name,
                Description = request.Description,
                ResourceKindCode = request.ResourceKindCode,
                OperatingPolicy = policyResult.Value,
                UsageTypes = usageTypesResult.Value,
                IsActive = true,
            };

            await _repository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(entity.Id);
        }
    }
}
