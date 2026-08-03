using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateBusinessUnitCommand
/// </summary>
public sealed class CreateBusinessUnitCommandHandler : IRequestHandler<CreateBusinessUnitCommand, Result<string>>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly ILegalEntityRepository _legalEntityRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateBusinessUnitCommandHandler(
        IBusinessUnitRepository repository,
        ILegalEntityRepository legalEntityRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _legalEntityRepository = legalEntityRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateBusinessUnitCommand request, CancellationToken ct)
    {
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

        var entity = new BusinessUnit
        {
            TenantId = _currentUser.TenantId,
            Name = request.Name,
            LegalEntityId = request.LegalEntityId,
            ParentBusinessUnitId = request.ParentBusinessUnitId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}