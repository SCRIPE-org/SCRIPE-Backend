using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using FacilityOperations.Application.Abstractions;
using FacilityOperations.Application.Authorization;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Commands;

/// <summary>
/// Handler for DeleteFacilityCommand
/// </summary>
public sealed class DeleteFacilityCommandHandler : IRequestHandler<DeleteFacilityCommand, Result>
{
    private readonly IFacilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFacilityOperationsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    public DeleteFacilityCommandHandler(
        IFacilityRepository repository,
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

    public async Task<Result> Handle(DeleteFacilityCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facility") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        if (await _repository.HasResourceProfilesAsync(id, ct))
        {
            return Error.Conflict(ErrorCodes.HasDependentChildren, _l["facility.hasResourceProfiles"]);
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
