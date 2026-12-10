using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for DeleteTeamCommand
/// </summary>
public sealed class DeleteTeamCommandHandler : IRequestHandler<DeleteTeamCommand, Result>
{
    private readonly ITeamRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDepartmentRepository? _departmentRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteTeamCommandHandler(
        ITeamRepository repository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDepartmentRepository? departmentRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _departmentRepository = departmentRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(DeleteTeamCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("team") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("team"));
        }

        // Same-shape guard as the fixed Compliance F-35 defect: the ambient tenant filter
        // intentionally lets a null-tenant (global/shared) row pass through for every tenant, so
        // it alone does not stop a tenant-scoped caller from deleting a row that isn't theirs.
        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("team") }]
            );
        }

        var department = entity.DepartmentNavigation
            ?? (
                _departmentRepository is not null
                    ? await _departmentRepository.GetByIdAsync(entity.DepartmentId, ct)
                    : null
            );
        if (department is null || department.IsDeleted)
        {
            if (
                !await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                    _scopeResolver,
                    _currentUser,
                    ct,
                    entity.TenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
                );
            }
        }
        else if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                department.BranchId,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("team") }]
            );
        }

        // Raised BEFORE Delete and inside the same unit of work, so the "organization.team deleted"
        // record reaches the outbox in the same transaction as the delete -- see
        // PartyKernel.Domain.Entities.PartyPerson.RaiseDeletedEvent for the ordering rationale, and
        // Team.RaiseDeletedEvent for what this lets CustomFields clear.
        entity.RaiseDeletedEvent();

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
