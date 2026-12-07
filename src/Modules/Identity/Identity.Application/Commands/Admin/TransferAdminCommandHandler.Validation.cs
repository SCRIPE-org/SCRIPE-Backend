using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="TransferAdminCommandHandler"/>.
/// </summary>
public sealed partial class TransferAdminCommandHandler
{
    /// <summary>
    /// Validates target tenant permissions, role compatibility, caller privilege, and guardian rules.
    /// </summary>
    private async Task<
        Result<(
            Identity.Domain.Entities.Tenant? TargetTenant,
            Identity.Domain.Entities.Role TargetRole
        )>
    > ValidateTransferTargetsAsync(
        TransferAdminCommand request,
        Identity.Domain.Entities.Admin admin,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct
    )
    {
        // 2. Validate Target Tenant (Optional - could be null for System)
        Identity.Domain.Entities.Tenant? targetTenant = null;
        if (!string.IsNullOrEmpty(request.TargetTenantId))
        {
            var decryptedTenantIdOrNull = _idEncryption.TryDecrypt(request.TargetTenantId);
            if (decryptedTenantIdOrNull is null)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }
            var decryptedTenantId = decryptedTenantIdOrNull.Value;

            if (
                !_currentUser.HasPermissionForTenant("admins.transfer", decryptedTenantId)
                || (accessibleTenantIds != null && !accessibleTenantIds.Contains(decryptedTenantId))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            targetTenant = await _tenantRepository.GetByIdAsync(decryptedTenantId, ct);

            if (targetTenant == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            if (admin.TenantId == targetTenant.Id)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["validation.invalidValue", new { field = _l.Entity("tenant") }]
                );
            }
        }
        else
        {
            // System Admin Transfer (No Tenant)
            if (!_currentUser.IsSystemProtectedAdmin)
            {
                return Error.Validation(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }
        }

        // 3. Validate Target Role
        var decryptedRoleIdOrNull = _idEncryption.TryDecrypt(request.TargetRoleId);
        if (decryptedRoleIdOrNull is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }
        var decryptedRoleId = decryptedRoleIdOrNull.Value;
        Identity.Domain.Entities.Role? targetRole;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferAdminCommandHandler.LoadTargetRole"
            )
        )
        {
            targetRole = await _roleRepository.GetByIdAsync(decryptedRoleId, ct);
        }

        if (targetRole == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // Validate Role belongs to Target Tenant (or is System/Global if System Admin)
        if (targetTenant != null)
        {
            // Moving to a Tenant
            if (targetRole.TenantId != targetTenant.Id && targetRole.TenantId != null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }
        else
        {
            // Moving to System
            if (targetRole.TenantId != null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }

        if (
            targetRole.Code == "SYSTEM_SUPER_ADMIN"
            && !(admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["role.protectedRoleExclusive"]);
        }

        var rolePrivilegeCheck = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            _roleRepository,
            _adminRepository,
            _currentUser,
            [targetRole],
            _l,
            ct
        );
        if (rolePrivilegeCheck.IsFailure)
            return rolePrivilegeCheck.Error;

        // Guardian validation: block transfer of protected or last super admin
        var targetTenantId = targetTenant?.Id ?? Guid.Empty;
        Result guardianResult;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferAdminCommandHandler.ValidateGuardian"
            )
        )
        {
            guardianResult = await _guardianService.ValidateAdminTransfer(
                admin.Id,
                targetTenantId,
                ct
            );
        }
        if (guardianResult.IsFailure)
        {
            return guardianResult.Error;
        }

        return (targetTenant, targetRole);
    }
}
