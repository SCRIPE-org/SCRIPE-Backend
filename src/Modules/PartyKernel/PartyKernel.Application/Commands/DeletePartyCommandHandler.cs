using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for DeletePartyCommand
/// </summary>
public sealed class DeletePartyCommandHandler : IRequestHandler<DeletePartyCommand, Result>
{
    private readonly IPartyRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IPartyTenantUsageStore _partyUsage;
    private readonly ICurrentUser _currentUser;

    public DeletePartyCommandHandler(
        IPartyRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        IPartyTenantUsageStore partyUsage,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _partyUsage = partyUsage;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeletePartyCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        if (entity.TenantId.HasValue && _currentUser.TenantId == entity.TenantId)
        {
            await _partyUsage.ReleaseAsync(entity.TenantId.Value, ct);
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
