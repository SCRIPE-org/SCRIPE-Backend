using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Application.Commands;

public sealed partial class UpdateStaffMemberCommandHandler
{
    private async Task<Result<(Guid? DeptGuid, string? DeptName)>> ResolvePrimaryDepartmentAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        Guid? homeBranchGuid,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.PrimaryDepartmentId))
        {
            if (!homeBranchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Home branch is required when assigning a primary department."
                );
            }
            var decDept = _idEncryption.TryDecrypt(request.PrimaryDepartmentId);
            if (decDept is null || decDept == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Department" }]
                );
            }
            var deptResult = await _departmentReader.GetByIdAsync(
                tenantId!.Value,
                decDept.Value,
                ct
            );
            if (deptResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
            }
            if (decDept.Value != entity.PrimaryDepartmentId && !deptResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive department."
                );
            }
            if (homeBranchGuid.HasValue && deptResult.Value.BranchId != homeBranchGuid.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the selected home branch."
                );
            }
            var deptName = !string.IsNullOrWhiteSpace(deptResult.Value.NameEn)
                ? deptResult.Value.NameEn
                : deptResult.Value.Name;
            return (decDept.Value, deptName);
        }

        if (
            request.PrimaryDepartmentId == ""
            || ShouldClear(request, nameof(UpdateStaffMemberCommand.PrimaryDepartmentId))
            || (
                request.PrimaryDepartmentId is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(
                    request,
                    nameof(UpdateStaffMemberCommand.PrimaryDepartmentId)
                )
            )
        )
        {
            return ((Guid?)null, null);
        }

        if (
            entity.PrimaryDepartmentId.HasValue
            && homeBranchGuid != entity.HomeBranchId
            && tenantId.HasValue
        )
        {
            if (!homeBranchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Home branch is required when assigning a primary department."
                );
            }
            var existingDeptResult = await _departmentReader.GetByIdAsync(
                tenantId.Value,
                entity.PrimaryDepartmentId.Value,
                ct
            );
            if (
                existingDeptResult.IsSuccess
                && existingDeptResult.Value.BranchId != homeBranchGuid.Value
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the selected home branch."
                );
            }
        }

        return (entity.PrimaryDepartmentId, null);
    }
}
