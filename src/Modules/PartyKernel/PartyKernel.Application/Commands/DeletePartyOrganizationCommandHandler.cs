using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for DeletePartyOrganizationCommand
/// </summary>
public sealed class DeletePartyOrganizationCommandHandler : IRequestHandler<DeletePartyOrganizationCommand, Result>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeletePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeletePartyOrganizationCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyOrganization") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyOrganization"));
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}