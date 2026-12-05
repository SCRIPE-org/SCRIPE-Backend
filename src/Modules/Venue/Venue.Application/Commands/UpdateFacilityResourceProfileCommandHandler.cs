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

/// <summary>Handler for <see cref="UpdateFacilityResourceProfileCommand"/>.</summary>
public sealed class UpdateFacilityResourceProfileCommandHandler
    : IRequestHandler<UpdateFacilityResourceProfileCommand, Result>
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;
    private readonly IVenueSportsContract? _sportsContract;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateFacilityResourceProfileCommandHandler"/>.
    /// </summary>
    public UpdateFacilityResourceProfileCommandHandler(
        IFacilityResourceProfileRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard,
        IVenueSportsContract? sportsContract = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _scopeGuard = scopeGuard;
        _sportsContract = sportsContract;
    }

    /// <summary>
    /// Updates an existing facility resource profile after enforcing scope and concurrency checks.
    /// </summary>
    public async Task<Result> Handle(
        UpdateFacilityResourceProfileCommand request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facilityResourceProfile") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facilityResourceProfile"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        if (request.RowVersion is not null && request.RowVersion.Length > 0)
        {
            if (
                entity.RowVersion is not null
                && entity.RowVersion.Length > 0
                && !entity.RowVersion.SequenceEqual(request.RowVersion)
            )
            {
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["venue.concurrencyConflict"]
                );
            }
            _unitOfWork.SetOriginalRowVersion(entity, request.RowVersion);
        }

        if (await _repository.CodeExistsAsync(entity.FacilityId, request.Code, id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("facilityResourceProfile")
            );
        }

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

        entity.Code = request.Code;
        entity.Name = request.Name;
        entity.Description = request.Description;
        entity.ResourceKindCode = request.ResourceKindCode;
        entity.OperatingPolicy = policyResult.Value;
        entity.UsageTypes = usageTypesResult.Value;

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["venue.concurrencyConflict"]);
        }

        return Result.Success();
    }
}
