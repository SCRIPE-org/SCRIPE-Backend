using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateBusinessUnitCommand
/// </summary>
public sealed class CreateBusinessUnitCommandHandler
    : IRequestHandler<CreateBusinessUnitCommand, Result<string>>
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
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _legalEntityRepository = legalEntityRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateBusinessUnitCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var legalEntityId = _idEncryption.TryDecrypt(request.LegalEntityId);
        if (legalEntityId is null || legalEntityId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("legalEntity") }]
            );
        }

        var legalEntity = await _legalEntityRepository.GetByIdAsync(legalEntityId.Value, ct);
        if (legalEntity == null || legalEntity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("legalEntity"));
        }

        if (legalEntity.TenantId != tenantId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("legalEntity") }]
            );
        }

        // A brand-new business unit can never be its own ancestor -- nothing can reference an id
        // that doesn't exist yet -- so the composition-cycle guard only applies on reparenting an
        // EXISTING business unit (see UpdateBusinessUnitCommandHandler).
        Guid? parentBusinessUnitId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentBusinessUnitId))
        {
            parentBusinessUnitId = _idEncryption.TryDecrypt(request.ParentBusinessUnitId);
            if (parentBusinessUnitId is null || parentBusinessUnitId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]
                );
            }

            var parent = await _repository.GetByIdAsync(parentBusinessUnitId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
            }

            if (parent.TenantId != tenantId.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
                );
            }
        }

        var entity = new BusinessUnit
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            LegalEntityId = legalEntityId.Value,
            ParentBusinessUnitId = parentBusinessUnitId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
