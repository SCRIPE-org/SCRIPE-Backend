using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateBusinessUnitCommand
/// </summary>
public sealed class UpdateBusinessUnitCommandHandler : IRequestHandler<UpdateBusinessUnitCommand, Result>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly ILegalEntityRepository _legalEntityRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateBusinessUnitCommandHandler(
        IBusinessUnitRepository repository,
        ILegalEntityRepository legalEntityRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _legalEntityRepository = legalEntityRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateBusinessUnitCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        var legalEntity = await _legalEntityRepository.GetByIdAsync(request.LegalEntityId, ct);
        if (legalEntity == null || legalEntity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("legalEntity"));
        }

        if (request.ParentBusinessUnitId.HasValue)
        {
            var parent = await _repository.GetByIdAsync(request.ParentBusinessUnitId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
            }
        }

        entity.Name = request.Name;
        entity.LegalEntityId = request.LegalEntityId;
        entity.ParentBusinessUnitId = request.ParentBusinessUnitId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}