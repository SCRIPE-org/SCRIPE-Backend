using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Validation;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Parent validation, cycle prevention, and uniqueness helpers for <see cref="UpdateDepartmentCommandHandler"/>.
/// </summary>
public sealed partial class UpdateDepartmentCommandHandler
{
    private async Task<Result<Guid?>> ValidateParentDepartmentAsync(
        UpdateDepartmentCommand request,
        Guid departmentId,
        Guid targetBranchId,
        Guid? effectiveTenantId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.ParentDepartmentId))
        {
            return (Guid?)null;
        }

        var parentDepartmentId = _idEncryption.TryDecrypt(request.ParentDepartmentId);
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
        if (
            CompositionCycleGuard.WouldCreateCycle(
                departmentId,
                parentDepartmentId.Value,
                ancestorIds
            )
        )
        {
            return Error.Validation(ErrorCodes.CompositionCycle, _l["department.compositionCycle"]);
        }

        if (parent.BranchId != targetBranchId)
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

        return parentDepartmentId;
    }

    private async Task<Result> CheckDuplicateCodeOrNameAsync(
        Guid tenantId,
        Guid branchId,
        Guid departmentId,
        string normalizedCode,
        string nameEn,
        string nameAr,
        CancellationToken ct
    )
    {
        if (await _repository.ExistsByCodeAsync(tenantId, normalizedCode, departmentId, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                $"A department with code '{normalizedCode}' already exists."
            );
        }

        if (
            await _repository.ExistsByNameInBranchAsync(
                tenantId,
                branchId,
                nameEn,
                nameAr,
                departmentId,
                ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "A department with the same name already exists in this branch."
            );
        }

        return Result.Success();
    }
}
