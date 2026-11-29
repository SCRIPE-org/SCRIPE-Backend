using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Commands;

using Entity = Integrations.Domain.Entities.Integration;

/// <summary>
/// Handler for CreateIntegrationCommand
/// </summary>
public sealed class CreateIntegrationCommandHandler
    : IRequestHandler<CreateIntegrationCommand, Result<string>>
{
    private readonly IIntegrationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIntegrationsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateIntegrationCommandHandler(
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

    public async Task<Result<string>> Handle(CreateIntegrationCommand request, CancellationToken ct)
    {
        // Check name uniqueness
        if (await _repository.NameExistsAsync(request.Name, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("integration"));
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
