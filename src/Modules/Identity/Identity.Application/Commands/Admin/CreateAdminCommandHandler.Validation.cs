using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="CreateAdminCommandHandler"/>.
/// </summary>
public sealed partial class CreateAdminCommandHandler
{
    /// <summary>
    /// Validates caller tenant scope, assigns role/group eligibility, and checks username and email uniqueness.
    /// </summary>
    private async Task<
        Result<(
            List<Guid> RoleIds,
            List<Guid> GroupIds,
            string Username,
            Identity.Domain.Entities.Tenant? ResolvedTenant
        )>
    > ValidateScopeAndAssignmentsAsync(CreateAdminCommand request, CancellationToken ct)
    {
        Identity.Domain.Entities.Tenant? resolvedTenant = null;

        // 🔒 SECURITY: ENFORCE SCOPE & QUOTA
        if (request.TenantId.HasValue)
        {
            // 1. Verify Scope Access (Can I create in this tenant?)
            // System admins (TenantId=null) can create anywhere, but we still check data scope if restricted
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "admins.create",
                ct
            );

            // If accessibleTenantIds is null, it means ALL tenants (Super Admin with global scope)
            if (
                accessibleTenantIds != null
                && !accessibleTenantIds.Contains(request.TenantId.Value)
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }

            // 2. Block admin creation if tenant is suspended
            resolvedTenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (resolvedTenant != null && resolvedTenant.IsSuspended)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, _l["auth.tenantSuspended"]);
            }
        }
        else
        {
            // SECURITY: request.TenantId is null, i.e. the caller is trying to create a GLOBAL
            // admin (IsSuperAdmin=true, TenantId=null). A data-scope-restricted caller must not
            // be able to reach that simply by omitting TenantId -- this branch was previously
            // missing entirely, so the whole scope check above was skipped whenever TenantId was
            // null. Mirrors CreateUserGroupCommandHandler's / CreateRoleCommandHandler's
            // equivalent guard for the same "create a global resource" shape.
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "admins.create",
                ct
            );
            if (accessibleTenantIds != null)
            {
                return Error.Validation(
                    ErrorCodes.RoleInsufficientPriority,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }

        // ===== VALIDATE ALL ROLES EXIST =====

        var roleIds = new List<Guid>();
        if (request.RoleIds != null)
        {
            foreach (var encryptedRoleId in request.RoleIds)
            {
                // A malformed entry becomes Guid.Empty (never a real role id)
                // rather than crashing the request -- it still counts toward
                // roleIds, so it correctly fails the existingRoleIds.Count !=
                // roleIds.Count check below exactly like any other
                // non-existent role id would, preserving the original
                // detection behavior without the crash.
                roleIds.Add(_idEncryption.TryDecrypt(encryptedRoleId) ?? Guid.Empty);
            }

            roleIds = roleIds.Distinct().ToList();

            // SECURITY: existence + SYSTEM_SUPER_ADMIN exclusivity + tenant-compatibility --
            // mirrors the checks AssignRoleToAdminCommandHandler applies when assigning a role
            // to an EXISTING admin. Without this, any caller holding the ordinary admins.create
            // permission could directly link SYSTEM_SUPER_ADMIN (TenantId=null, so it always
            // resolves as "existing" regardless of the caller's own tenant scope) to a
            // brand-new admin, or link a role belonging to a different tenant than this new
            // admin's own request.TenantId.
            var roleValidation = await RoleAssignabilityGuard.ValidateRoleIdsAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                roleIds,
                request.TenantId,
                _l,
                ct
            );
            if (roleValidation.IsFailure)
                return roleValidation.Error;
        }

        // ===== VALIDATE ALL GROUPS EXIST =====

        var groupIds = new List<Guid>();
        if (request.UserGroupIds != null)
        {
            foreach (var encryptedGroupId in request.UserGroupIds)
            {
                // Same treatment as roleIds above: a malformed entry becomes
                // Guid.Empty so it still fails the existingGroupIds.Count !=
                // groupIds.Count check below, rather than crashing.
                groupIds.Add(_idEncryption.TryDecrypt(encryptedGroupId) ?? Guid.Empty);
            }

            groupIds = groupIds.Distinct().ToList();

            // SECURITY: existence + tenant-compatibility + privilege escalation -- a group's
            // linked roles grant their full permission set to every member, so attaching a
            // brand-new admin to an existing, more-privileged group must be gated by the same
            // priority/permission-subset check as a direct role assignment.
            var groupValidation = await RoleAssignabilityGuard.ValidateUserGroupIdsAsync(
                _userGroupRepository,
                _roleRepository,
                _adminRepository,
                _currentUser,
                groupIds,
                request.TenantId,
                _l,
                ct
            );
            if (groupValidation.IsFailure)
                return groupValidation.Error;
        }

        // ===== VALIDATE USERNAME =====

        // Build tenant code prefix
        string prefix = "system";
        if (request.TenantId.HasValue)
        {
            resolvedTenant ??= await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (resolvedTenant == null)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["entity.notFound", new { entity = _l["fields.tenant"] }]
                );
            }

            prefix = resolvedTenant.Code;
        }
        var username = $"{prefix}_{request.Username}";

        if (await _adminRepository.UsernameExistsAsync(username, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.username"] }]
            );
        }

        // ===== VALIDATE EMAIL UNIQUENESS (scoped to same tenant) =====

        var trimmedEmail = request.Email?.Trim();
        if (!string.IsNullOrEmpty(trimmedEmail))
        {
            var existingByEmail = await _adminRepository.GetByEmailAsync(
                trimmedEmail,
                request.TenantId,
                ct
            );
            if (existingByEmail != null && existingByEmail.TenantId == request.TenantId)
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l["validation.unique", new { field = _l["fields.email"] }]
                );
            }
        }

        return (roleIds, groupIds, username, resolvedTenant);
    }
}
