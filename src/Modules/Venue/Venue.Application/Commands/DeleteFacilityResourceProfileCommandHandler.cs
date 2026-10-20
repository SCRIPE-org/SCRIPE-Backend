using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for DeleteFacilityResourceProfileCommand
/// </summary>
public sealed class DeleteFacilityResourceProfileCommandHandler : IRequestHandler<DeleteFacilityResourceProfileCommand, Result>
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    [Obsolete]
    private readonly IFacilityOperationsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    [Obsolete]
    public DeleteFacilityResourceProfileCommandHandler(
        IFacilityResourceProfileRepository repository,
        IIdEncryptionService idEncryption,
        IFacilityOperationsUnitOfWork unitOfWork,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _scopeGuard = scopeGuard;
    }

    public async Task<Result> Handle(DeleteFacilityResourceProfileCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facilityResourceProfile") }]);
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

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
