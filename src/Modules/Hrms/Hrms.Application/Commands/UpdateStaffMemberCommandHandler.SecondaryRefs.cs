using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Application.Commands;

public sealed partial class UpdateStaffMemberCommandHandler
{
    private async Task<Result<List<Guid>>> ResolveAdditionalDepartmentsAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        Guid? homeBranchGuid,
        Guid? primaryDeptGuid,
        CancellationToken ct
    )
    {
        var prevAdditionalDepts = entity.AdditionalDepartmentIds?.ToList() ?? [];
        var additionalDeptGuids =
            request.AdditionalDepartmentIds is null
            && !ShouldClear(request, nameof(UpdateStaffMemberCommand.AdditionalDepartmentIds))
                ? prevAdditionalDepts.ToList()
                : new List<Guid>();

        if (request.AdditionalDepartmentIds != null && request.AdditionalDepartmentIds.Count > 0)
        {
            foreach (var rawId in request.AdditionalDepartmentIds)
            {
                if (string.IsNullOrWhiteSpace(rawId))
                    continue;
                if (!homeBranchGuid.HasValue)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Home branch is required when assigning additional departments."
                    );
                }
                var decDept = _idEncryption.TryDecrypt(rawId);
                if (decDept is null || decDept == Guid.Empty)
                {
                    return Error.NotFound(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = "Department" }]
                    );
                }
                if (decDept.Value == primaryDeptGuid)
                    continue;

                var deptResult = await _departmentReader.GetByIdAsync(
                    tenantId!.Value,
                    decDept.Value,
                    ct
                );
                if (deptResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
                }
                if (!prevAdditionalDepts.Contains(decDept.Value) && !deptResult.Value.IsActive)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Cannot assign employee to an inactive additional department."
                    );
                }
                if (homeBranchGuid.HasValue && deptResult.Value.BranchId != homeBranchGuid.Value)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Additional departments must belong to the selected home branch."
                    );
                }
                if (!additionalDeptGuids.Contains(decDept.Value))
                {
                    additionalDeptGuids.Add(decDept.Value);
                }
            }
        }

        return additionalDeptGuids;
    }

    private async Task<
        Result<(Guid? JobDefGuid, Guid? JobGradeGuid)>
    > ResolveJobDefinitionAndGradeAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        Guid? jobDefGuid = entity.JobDefinitionId;
        if (!string.IsNullOrWhiteSpace(request.JobDefinitionId))
        {
            var decJob = _idEncryption.TryDecrypt(request.JobDefinitionId);
            if (decJob is null || decJob == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Position" }]
                );
            }
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(decJob.Value, ct);
            if (
                jobDef == null
                || jobDef.IsDeleted
                || (tenantId.HasValue && jobDef.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Position not found.");
            }
            jobDefGuid = decJob.Value;
        }
        else if (
            request.JobDefinitionId == ""
            || ShouldClear(request, nameof(UpdateStaffMemberCommand.JobDefinitionId))
            || (
                request.JobDefinitionId is null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.JobDefinitionId))
            )
        )
        {
            jobDefGuid = null;
        }

        Guid? jobGradeGuid = entity.JobGradeId;
        if (!string.IsNullOrWhiteSpace(request.JobGradeId))
        {
            var decGrade = _idEncryption.TryDecrypt(request.JobGradeId);
            if (decGrade is null || decGrade == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Grade" }]
                );
            }
            var jobGrade = await _jobGradeRepository.GetByIdAsync(decGrade.Value, ct);
            if (
                jobGrade == null
                || jobGrade.IsDeleted
                || (tenantId.HasValue && jobGrade.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
            }
            jobGradeGuid = decGrade.Value;
        }
        else if (
            request.JobGradeId == ""
            || ShouldClear(request, nameof(UpdateStaffMemberCommand.JobGradeId))
            || (
                request.JobGradeId is null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.JobGradeId))
            )
        )
        {
            jobGradeGuid = null;
        }

        return (jobDefGuid, jobGradeGuid);
    }

    private async Task<Result<Guid?>> ResolveDirectManagerAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.DirectManagerId))
        {
            var decMgr = _idEncryption.TryDecrypt(request.DirectManagerId);
            if (decMgr is null || decMgr == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
                );
            }
            if (decMgr.Value == entity.Id)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "An employee cannot be their own manager."
                );
            }
            if (await _repository.CheckManagerCycleAsync(entity.Id, decMgr.Value, ct))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Direct manager assignment creates a cyclic reporting relationship."
                );
            }
            var manager = await _repository.GetByIdAsync(decMgr.Value, ct);
            if (
                manager == null
                || manager.IsDeleted
                || (tenantId.HasValue && manager.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Direct manager not found in tenant.");
            }
            if (!manager.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Direct manager must be an active staff member."
                );
            }
            if (
                _scopeResolver is not null
                && tenantId.HasValue
                && manager.HomeBranchId.HasValue
                && !await _scopeResolver.CanAccessBranchAsync(
                    tenantId.Value,
                    manager.HomeBranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Direct manager belongs to a branch outside your operational scope."
                );
            }
            return decMgr.Value;
        }

        if (
            request.DirectManagerId == ""
            || ShouldClear(request, nameof(UpdateStaffMemberCommand.DirectManagerId))
            || (
                request.DirectManagerId is null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.DirectManagerId))
            )
        )
        {
            return (Guid?)null;
        }

        return entity.DirectManagerId;
    }
}
