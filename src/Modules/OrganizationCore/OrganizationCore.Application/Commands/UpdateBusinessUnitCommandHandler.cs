using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Validation;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateBusinessUnitCommand
/// </summary>
public sealed class UpdateBusinessUnitCommandHandler
    : IRequestHandler<UpdateBusinessUnitCommand, Result>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly ILegalEntityRepository _legalEntityRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateBusinessUnitCommandHandler(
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

    public async Task<Result> Handle(UpdateBusinessUnitCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        // Same-shape guard as the fixed Compliance F-35 defect: the ambient tenant filter
        // intentionally lets a null-tenant (global/shared) row pass through for every tenant, so
        // it alone does not stop a tenant-scoped caller from mutating a row that isn't theirs.
        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
            );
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

        var expectedTenantId = _currentUser.TenantId ?? entity.TenantId;
        if (legalEntity.TenantId != expectedTenantId)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("legalEntity") }]
            );
        }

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

            if (parent.TenantId != expectedTenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
                );
            }

            // Cycle prevention: a unit can't become its own ancestor -- neither directly
            // (self-parenting) nor transitively (the proposed parent's own ancestor chain
            // already contains this unit, e.g. A -> B -> A). Every existing check up to this
            // point only verifies the parent exists and isn't soft-deleted; neither says
            // anything about whether the resulting tree is acyclic, so this walk is the only
            // thing standing between a client request and a permission-inheritance/org-chart
            // recursive walk looping forever.
            var ancestorIds = await _repository.GetAncestorIdsAsync(parentBusinessUnitId.Value, ct);
            if (CompositionCycleGuard.WouldCreateCycle(id, parentBusinessUnitId.Value, ancestorIds))
            {
                return Error.Validation(
                    ErrorCodes.CompositionCycle,
                    _l["businessUnit.compositionCycle"]
                );
            }
        }

        entity.Name = request.Name;
        entity.LegalEntityId = legalEntityId.Value;
        entity.ParentBusinessUnitId = parentBusinessUnitId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
