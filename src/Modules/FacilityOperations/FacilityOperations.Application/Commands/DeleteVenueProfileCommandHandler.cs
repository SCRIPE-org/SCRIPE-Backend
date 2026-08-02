using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using FacilityOperations.Application.Abstractions;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Commands;

/// <summary>
/// Handler for DeleteVenueProfileCommand
/// </summary>
public sealed class DeleteVenueProfileCommandHandler : IRequestHandler<DeleteVenueProfileCommand, Result>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFacilityOperationsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteVenueProfileCommandHandler(
        IVenueProfileRepository repository,
        IIdEncryptionService idEncryption,
        IFacilityOperationsUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteVenueProfileCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("venueProfile") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("venueProfile"));
        }

        // A venue that still owns facilities cannot be deleted out from under them —
        // deleting the parent silently would strand the child aggregates.
        if (await _repository.HasFacilitiesAsync(id, ct))
        {
            return Error.Conflict(ErrorCodes.HasDependentChildren, _l["venueProfile.hasFacilities"]);
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}