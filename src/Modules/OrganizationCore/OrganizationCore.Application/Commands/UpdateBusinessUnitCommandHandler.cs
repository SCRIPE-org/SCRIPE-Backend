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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateBusinessUnitCommandHandler(
        IBusinessUnitRepository repository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateBusinessUnitCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        entity.Name = request.Name;
        entity.LegalEntityId = request.LegalEntityId;
        entity.ParentBusinessUnitId = request.ParentBusinessUnitId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}