using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using FacilityOperations.Application.Abstractions;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Commands;

using Entity = FacilityOperations.Domain.Entities.Facility;

/// <summary>Handler for CreateFacilityCommand.</summary>
public sealed class CreateFacilityCommandHandler : IRequestHandler<CreateFacilityCommand, Result<string>>
{
    private readonly IFacilityRepository _repository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFacilityOperationsUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateFacilityCommandHandler(
        IFacilityRepository repository,
        IVenueProfileRepository venueProfileRepository,
        IIdEncryptionService idEncryption,
        IFacilityOperationsUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _venueProfileRepository = venueProfileRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateFacilityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var venueProfileId = _idEncryption.TryDecrypt(request.VenueProfileId);
        if (!venueProfileId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("venueProfile") }]);
        }

        // Same-module parent — a direct repository lookup, not a cross-module reader. The
        // global tenant query filter already means a foreign-tenant venue is invisible here,
        // so "not found" and "belongs to another tenant" collapse to the same NotFound.
        var venue = await _venueProfileRepository.GetByIdAsync(venueProfileId.Value, ct);
        if (venue == null || venue.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("venueProfile"));
        }

        var maxFacilities = await _featureChecker.GetLimitAsync(tenantId.Value, "Venue.MaxFacilities", ct);
        if (maxFacilities >= 0)
        {
            var currentCount = await _repository.CountForTenantAsync(ct);
            if (currentCount >= maxFacilities)
            {
                return Error.Validation(ErrorCodes.QuotaExceeded, _l["facility.quotaExceeded"]);
            }
        }

        if (await _repository.CodeExistsAsync(venueProfileId.Value, request.Code, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("facility"));
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            VenueProfileId = venueProfileId.Value,
            Code = request.Code,
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
