using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="SyncAdminRolesCommandHandler"/>.
/// </summary>
public sealed partial class SyncAdminRolesCommandHandler
{
    /// <summary>
    /// Decrypts incoming role assignments, enforces tenant compatibility, and checks privilege escalation.
    /// </summary>
    private async Task<
        Result<List<(Guid RoleId, Guid? TenantId, bool InheritToChildren)>>
    > ValidateAndResolveAssignmentsAsync(
        SyncAdminRolesCommand request,
        Identity.Domain.Entities.Admin admin,
        Guid? scopeTenantId,
        CancellationToken ct
    )
    {
        // 3. Decrypt and validate all incoming RoleIds
        var requestedAssignments =
            new List<(Guid RoleId, Guid? TenantId, bool InheritToChildren)>();
        foreach (var assignment in request.Assignments)
        {
            var roleId = _idEncryption.TryDecrypt(assignment.RoleId);
            if (!roleId.HasValue)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

            Guid? tenantId = null;
            if (!string.IsNullOrEmpty(assignment.TenantId))
            {
                tenantId = _idEncryption.TryDecrypt(assignment.TenantId);
                if (!tenantId.HasValue)
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            // Scope Validation: Ensure assignment matches the requested scope
            if (tenantId != scopeTenantId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }

            requestedAssignments.Add((roleId.Value, tenantId, assignment.InheritToChildren));
        }

        var rolesById = (
            await _roleRepository.GetByIdsAsync(
                requestedAssignments.Select(assignment => assignment.RoleId).Distinct(),
                ct
            )
        ).ToDictionary(role => role.Id);

        var decryptedAssignments =
            new List<(Guid RoleId, Guid? TenantId, bool InheritToChildren)>();
        var seenAssignmentKeys = new HashSet<(Guid RoleId, Guid? TenantId)>();
        foreach (var (roleId, tenantId, inheritToChildren) in requestedAssignments)
        {
            if (!rolesById.TryGetValue(roleId, out var role))
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

            // Validate role-tenant compatibility
            if (role.TenantId.HasValue && role.TenantId != tenantId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }

            if (!seenAssignmentKeys.Add((roleId, tenantId)))
                continue;

            decryptedAssignments.Add((roleId, tenantId, inheritToChildren));

            // SECURITY: SYSTEM_SUPER_ADMIN role is exclusive to the protected system admin
            if (
                role.Code == "SYSTEM_SUPER_ADMIN"
                && !(admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null)
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["role.protectedRoleExclusive"]);
            }
        }

        // 4. Privilege Escalation Check — delegates to the same vetted priority +
        // permission-subset check AssignRoleToAdminCommandHandler/RoleAssignabilityGuard use
        // everywhere else a role gets linked to an admin. This used to be its own inline
        // priority-only copy here (weaker comparison, and no permission-subset check at all —
        // a caller could sync themselves/another admin into a same-priority role granting
        // permissions they didn't already hold). SYSTEM_SUPER_ADMIN exclusivity and
        // role-tenant compatibility are already fully checked above (step 3), so this only
        // needs the roles being assigned.
        var rolesBeingAssigned = decryptedAssignments
            .Select(a => rolesById[a.RoleId])
            .DistinctBy(role => role.Id)
            .ToList();
        var privilegeCheck = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            _roleRepository,
            _adminRepository,
            _currentUser,
            rolesBeingAssigned,
            _l,
            ct
        );
        if (privilegeCheck.IsFailure)
            return privilegeCheck.Error;

        return decryptedAssignments;
    }
}
