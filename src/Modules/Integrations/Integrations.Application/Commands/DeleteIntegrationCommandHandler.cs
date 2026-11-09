using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Commands;

/// <summary>
/// Handler for DeleteIntegrationCommand
/// </summary>
public sealed class DeleteIntegrationCommandHandler
    : IRequestHandler<DeleteIntegrationCommand, Result>
{
    private readonly IIntegrationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteIntegrationCommandHandler(
        IIntegrationRepository repository,
        IIdEncryptionService idEncryption,
        IIntegrationsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteIntegrationCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("integration") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("integration"));
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
