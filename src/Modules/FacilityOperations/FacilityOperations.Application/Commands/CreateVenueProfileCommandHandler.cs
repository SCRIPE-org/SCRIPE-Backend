using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using FacilityOperations.Application.Abstractions;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Commands;

using Entity = FacilityOperations.Domain.Entities.VenueProfile;

/// <summary>Handler for CreateVenueProfileCommand.</summary>
public sealed class CreateVenueProfileCommandHandler : IRequestHandler<CreateVenueProfileCommand, Result<string>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFacilityOperationsUnitOfWork _unitOfWork;
    private readonly ISiteReader _siteReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateVenueProfileCommandHandler(
        IVenueProfileRepository repository,
        IIdEncryptionService idEncryption,
        IFacilityOperationsUnitOfWork unitOfWork,
        ISiteReader siteReader,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _siteReader = siteReader;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateVenueProfileCommand request, CancellationToken ct)
    {
        // Trusted tenant context only — EffectiveTenantId honours a system admin's
        // X-Tenant-Context override; the raw TenantId claim does not. Fail closed
        // when no tenant context is present rather than defaulting or accepting one
        // from the request.
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var siteId = _idEncryption.TryDecrypt(request.SiteId);
        if (!siteId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("site") }]);
        }

        // Fail closed (D-25): a foreign or non-existent site returns the identical NotFound —
        // a caller can never distinguish "does not exist" from "belongs to another tenant".
        var siteResult = await _siteReader.GetByIdAsync(tenantId.Value, siteId.Value, ct);
        if (!siteResult.IsSuccess)
        {
            return siteResult.Error;
        }

        if (await _repository.CodeExistsAsync(request.Code, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("venueProfile"));
        }

        if (await _repository.NameExistsAsync(request.Name, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("venueProfile"));
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            SiteId = siteId.Value,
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
