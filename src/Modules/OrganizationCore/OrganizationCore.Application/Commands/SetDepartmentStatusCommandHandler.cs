using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for SetDepartmentStatusCommand.
/// </summary>
public sealed class SetDepartmentStatusCommandHandler
    : IRequestHandler<SetDepartmentStatusCommand, Result>
{
    private readonly IDepartmentRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public SetDepartmentStatusCommandHandler(
        IDepartmentRepository repository,
        IBranchRepository branchRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(SetDepartmentStatusCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("department") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.BranchId,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        if (request.IsActive)
        {
            var branch = await _branchRepository.GetByIdAsync(entity.BranchId, ct);
            if (branch == null || branch.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
            }

            if (entity.TenantId.HasValue && branch.TenantId != entity.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
                );
            }

            if (!branch.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot activate a department belonging to an inactive branch."
                );
            }

            if (entity.ParentDepartmentId.HasValue)
            {
                var parent = await _repository.GetByIdAsync(entity.ParentDepartmentId.Value, ct);
                if (parent == null || parent.IsDeleted)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
                }

                if (entity.TenantId.HasValue && parent.TenantId != entity.TenantId)
                {
                    return Error.Forbidden(
                        ErrorCodes.TenantAccessDenied,
                        _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                    );
                }

                if (!parent.IsActive)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Cannot activate a department whose parent department is inactive."
                    );
                }
            }
        }

        entity.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
