using Core.Application.Common;
using Identity.Application.Services;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Partial implementation of <see cref="AssignPermissionsToRoleCommandHandler"/>.
/// </summary>
public sealed partial class AssignPermissionsToRoleCommandHandler
{
    /// <summary>
    /// Parses incoming permission IDs and enforces fail-closed existence, escalation, platform-only, tenant-entitlement, and required-field guards.
    /// </summary>
    private Task<
        Result<(
            List<(
                Guid PermissionId,
                string? Scope,
                List<string>? Restrictions,
                string? RecordScope
            )> Assignments,
            HashSet<string> PermissionCodes
        )>
    > ParseAndValidateAssignmentsAsync(
        Identity.Domain.Entities.Role role,
        AssignPermissionsToRoleCommand request,
        CancellationToken ct
    ) =>
        RolePermissionAssignmentValidator.ValidateAndResolveAsync(
            role.TenantId,
            request.Permissions,
            rawPermissionIds: null,
            _currentUser,
            _idEncryption,
            _permissionRepository,
            _tenantPermissionRepository,
            _requiredFields,
            _l,
            ct
        );
}
