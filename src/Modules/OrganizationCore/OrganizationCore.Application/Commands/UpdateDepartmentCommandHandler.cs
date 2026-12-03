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
/// Handler for UpdateDepartmentCommand
/// </summary>
public sealed class UpdateDepartmentCommandHandler
    : IRequestHandler<UpdateDepartmentCommand, Result>
{
    private readonly IDepartmentRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateDepartmentCommandHandler(
        IDepartmentRepository repository,
        IBranchRepository branchRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateDepartmentCommand request, CancellationToken ct)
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

        // Same-shape guard as the fixed Compliance F-35 defect: the ambient tenant filter
        // intentionally lets a null-tenant (global/shared) row pass through for every tenant, so
        // it alone does not stop a tenant-scoped caller from mutating a row that isn't theirs.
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

        var branchId = _idEncryption.TryDecrypt(request.BranchId);
        if (branchId is null || branchId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("branch") }]
            );
        }

        var branch = await _branchRepository.GetByIdAsync(branchId.Value, ct);
        if (branch == null || branch.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        var effectiveTenantId = _currentUser.TenantId ?? entity.TenantId;
        if (_currentUser.TenantId.HasValue)
        {
            if (branch.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
                );
            }
        }
        else if (entity.TenantId.HasValue && branch.TenantId != entity.TenantId)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }
        else if (!branch.TenantId.HasValue)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }
        else
        {
            effectiveTenantId = branch.TenantId;
        }

        if (!branch.IsActive)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a department to an inactive branch."
            );
        }

        Guid? parentDepartmentId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentDepartmentId))
        {
            parentDepartmentId = _idEncryption.TryDecrypt(request.ParentDepartmentId);
            if (parentDepartmentId is null || parentDepartmentId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("department") }]
                );
            }

            var parent = await _repository.GetByIdAsync(parentDepartmentId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
            }

            if (parent.TenantId != effectiveTenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                );
            }

            // Cycle prevention: a department can't become its own ancestor -- neither directly
            // (self-parenting) nor transitively (the proposed parent's own ancestor chain
            // already contains this department, e.g. A -> B -> A).
            var ancestorIds = await _repository.GetAncestorIdsAsync(parentDepartmentId.Value, ct);
            if (CompositionCycleGuard.WouldCreateCycle(id, parentDepartmentId.Value, ancestorIds))
            {
                return Error.Validation(
                    ErrorCodes.CompositionCycle,
                    _l["department.compositionCycle"]
                );
            }

            if (parent.BranchId != branchId.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Parent department must belong to the same branch."
                );
            }

            if (!parent.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Parent department must be active."
                );
            }
        }

        var nameEn = !string.IsNullOrWhiteSpace(request.NameEn)
            ? request.NameEn.Trim()
            : (request.Name ?? string.Empty).Trim();
        var nameAr = !string.IsNullOrWhiteSpace(request.NameAr)
            ? request.NameAr.Trim()
            : (!string.IsNullOrWhiteSpace(entity.NameAr) ? entity.NameAr : nameEn);
        var displayName = !string.IsNullOrWhiteSpace(request.Name) ? request.Name.Trim() : nameEn;
        var normalizedCode = !string.IsNullOrWhiteSpace(request.Code)
            ? request.Code.Trim().ToUpperInvariant()
            : (
                !string.IsNullOrWhiteSpace(entity.Code)
                    ? entity.Code
                    : $"DEPT-{entity.Id.ToString("N")[..8].ToUpperInvariant()}"
            );

        if (effectiveTenantId.HasValue)
        {
            if (
                await _repository.ExistsByCodeAsync(
                    effectiveTenantId.Value,
                    normalizedCode,
                    entity.Id,
                    ct
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    $"A department with code '{normalizedCode}' already exists."
                );
            }

            if (
                await _repository.ExistsByNameInBranchAsync(
                    effectiveTenantId.Value,
                    branchId.Value,
                    nameEn,
                    nameAr,
                    entity.Id,
                    ct
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "A department with the same name already exists in this branch."
                );
            }
        }

        entity.Code = normalizedCode;
        entity.Name = displayName;
        entity.NameEn = nameEn;
        entity.NameAr = nameAr;
        if (request.Description != null)
        {
            entity.Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim();
        }
        entity.BranchId = branchId.Value;
        entity.ParentDepartmentId = parentDepartmentId;
        if (request.IsActive.HasValue)
        {
            entity.IsActive = request.IsActive.Value;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
