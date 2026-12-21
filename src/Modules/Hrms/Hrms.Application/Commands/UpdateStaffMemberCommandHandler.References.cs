using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;

namespace Hrms.Application.Commands;

public sealed partial class UpdateStaffMemberCommandHandler
{
    private sealed record ResolvedOrgPlacement(
        Guid? HomeBranchGuid,
        string? NewBranchName,
        Guid? PrimaryDeptGuid,
        string? NewPrimaryDeptName,
        List<Guid> AdditionalDeptGuids,
        Guid? JobDefGuid,
        Guid? JobGradeGuid,
        Guid? ManagerGuid
    );

    private async Task<Result<Guid?>> ResolveIdentityUserAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrEmpty(request.IdentityUserId))
        {
            var decryptedIdentityUserId = _idEncryption.TryDecrypt(request.IdentityUserId);
            if (decryptedIdentityUserId is null || decryptedIdentityUserId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("user") }]
                );
            }

            if (entity.TenantId.HasValue)
            {
                var adminResult = await _adminReader.GetByIdAsync(
                    entity.TenantId.Value,
                    decryptedIdentityUserId.Value,
                    ct
                );
                if (adminResult.IsFailure)
                {
                    var userResult = await _customerAccountReader.GetByIdAsync(
                        entity.TenantId.Value,
                        decryptedIdentityUserId.Value,
                        ct
                    );
                    if (userResult.IsFailure)
                    {
                        return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                    }
                }

                if (
                    await _repository.ExistsByIdentityUserIdAsync(
                        entity.TenantId.Value,
                        decryptedIdentityUserId.Value,
                        entity.Id,
                        ct
                    )
                )
                {
                    return Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        "This Identity user is already linked to another active staff profile."
                    );
                }
            }

            return decryptedIdentityUserId.Value;
        }

        if (
            request.IdentityUserId == ""
            || (
                request.IdentityUserId is null
                && ShouldClear(request, nameof(UpdateStaffMemberCommand.IdentityUserId))
            )
            || (
                request.IdentityUserId is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.IdentityUserId))
            )
        )
        {
            return (Guid?)null;
        }

        return entity.IdentityUserId;
    }

    private async Task<Result<ResolvedOrgPlacement>> ResolveOrgPlacementAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var branchRes = await ResolveHomeBranchAsync(request, entity, tenantId, ct);
        if (branchRes.IsFailure)
        {
            return branchRes.Error;
        }
        var (homeBranchGuid, newBranchName) = branchRes.Value;

        if (homeBranchGuid != entity.HomeBranchId)
        {
            if (homeBranchGuid.HasValue)
            {
                if (
                    !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                        _scopeResolver,
                        _currentUser,
                        homeBranchGuid.Value,
                        ct,
                        entity.TenantId ?? tenantId
                    )
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Operational branch scope denies moving staff into the target branch."
                    );
                }
            }
            else if (
                !await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                    _scopeResolver,
                    _currentUser,
                    ct,
                    entity.TenantId ?? tenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Tenant-wide operational scope is required to clear a staff member's home branch."
                );
            }
        }

        var primaryRes = await ResolvePrimaryDepartmentAsync(
            request,
            entity,
            tenantId,
            homeBranchGuid,
            ct
        );
        if (primaryRes.IsFailure)
        {
            return primaryRes.Error;
        }
        var (primaryDeptGuid, newPrimaryDeptName) = primaryRes.Value;

        var additionalRes = await ResolveAdditionalDepartmentsAsync(
            request,
            entity,
            tenantId,
            homeBranchGuid,
            primaryDeptGuid,
            ct
        );
        if (additionalRes.IsFailure)
        {
            return additionalRes.Error;
        }

        var jobRes = await ResolveJobDefinitionAndGradeAsync(request, entity, tenantId, ct);
        if (jobRes.IsFailure)
        {
            return jobRes.Error;
        }

        var managerRes = await ResolveDirectManagerAsync(request, entity, tenantId, ct);
        if (managerRes.IsFailure)
        {
            return managerRes.Error;
        }

        return new ResolvedOrgPlacement(
            homeBranchGuid,
            newBranchName,
            primaryDeptGuid,
            newPrimaryDeptName,
            additionalRes.Value,
            jobRes.Value.JobDefGuid,
            jobRes.Value.JobGradeGuid,
            managerRes.Value
        );
    }

    private async Task<Result<(Guid? BranchGuid, string? BranchName)>> ResolveHomeBranchAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.HomeBranchId))
        {
            var decBranch = _idEncryption.TryDecrypt(request.HomeBranchId);
            if (decBranch is null || decBranch == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Branch" }]
                );
            }
            var branchResult = await _branchReader.GetByIdAsync(
                tenantId!.Value,
                decBranch.Value,
                ct
            );
            if (branchResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Branch not found in tenant.");
            }
            if (decBranch.Value != entity.HomeBranchId && !branchResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive branch."
                );
            }
            return (decBranch.Value, branchResult.Value.Name);
        }

        if (
            request.HomeBranchId == ""
            || ShouldClear(request, nameof(UpdateStaffMemberCommand.HomeBranchId))
            || IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.HomeBranchId))
        )
        {
            return ((Guid?)null, null);
        }

        return (entity.HomeBranchId, null);
    }
}
