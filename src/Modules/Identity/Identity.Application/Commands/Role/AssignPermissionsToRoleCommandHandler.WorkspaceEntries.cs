using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Audits stale per-workspace entry policies and invalidates navigation stamps when role permissions change.
/// </summary>
public sealed partial class AssignPermissionsToRoleCommandHandler
{
    private async Task AuditStaleWorkspaceEntryPoliciesAsync(
        RoleEntity role,
        IReadOnlySet<string> newPermissionCodes,
        CancellationToken ct
    )
    {
        if (
            role.IsSystem
            || _roleWorkspaceEntryPolicyRepository is null
            || _landingTargetValidator is null
            || (_logger is null && _auditService is null)
        )
        {
            return;
        }

        var policies = await _roleWorkspaceEntryPolicyRepository.GetByRoleIdAsync(role.Id, ct);
        if (policies.Count == 0)
            return;

        foreach (var policy in policies)
        {
            if (policy.IsDeleted)
                continue;

            var wsKey = policy.Workspace?.Key;
            var slug = policy.MenuItem?.Slug;
            if (string.IsNullOrWhiteSpace(wsKey) || string.IsNullOrWhiteSpace(slug))
                continue;

            var target = $"menu:{slug}";
            var validation = await _landingTargetValidator.ValidateWorkspaceEntryForRoleAsync(
                wsKey,
                target,
                role.TenantId,
                newPermissionCodes,
                isSystemRole: role.IsSystem,
                ct
            );

            if (validation.IsFailure)
            {
                _logger?.LogWarning(
                    "Role {RoleId} ({RoleCode}) has stale workspace entry policy for '{WorkspaceKey}' -> '{Target}' (Enforced={IsEnforced}) after permission assignment update: {Reason}",
                    role.Id,
                    role.Code,
                    wsKey,
                    target,
                    policy.IsEnforced,
                    validation.Error.Message
                );

                if (_auditService is not null)
                {
                    await _auditService.LogSecurityEventAsync(
                        "role.stale_landing_policy",
                        $"Role={role.Code};RoleId={role.Id};Workspace={wsKey};Target={target};Enforced={policy.IsEnforced};Reason={validation.Error.Code}",
                        ct
                    );
                }
            }
        }
    }

    private Task BumpRoleNavigationCacheAfterPermissionChangeAsync(
        Guid? roleTenantId,
        CancellationToken ct
    ) =>
        WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
            _navCacheStampService,
            roleTenantId,
            ct
        );
}
