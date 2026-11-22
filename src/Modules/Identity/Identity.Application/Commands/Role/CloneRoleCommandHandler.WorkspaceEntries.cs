using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Partial helper for <see cref="CloneRoleCommandHandler"/> copying permission-verified
/// <see cref="RoleWorkspaceEntryPolicy"/> records onto newly cloned roles.
/// </summary>
public sealed partial class CloneRoleCommandHandler
{
    private async Task CloneWorkspaceEntryPoliciesAsync(
        Identity.Domain.Entities.Role sourceRole,
        Identity.Domain.Entities.Role newRole,
        HashSet<string> clonedPermissionCodes,
        CancellationToken ct
    )
    {
        if (sourceRole.IsTenantSuperAdmin || _roleWorkspaceEntryPolicyRepository is null)
            return;

        var sourcePolicies = await _roleWorkspaceEntryPolicyRepository.GetByRoleIdAsync(
            sourceRole.Id,
            ct
        );
        if (sourcePolicies.Count == 0)
            return;

        foreach (var sourcePolicy in sourcePolicies)
        {
            if (
                sourcePolicy.IsDeleted
                || sourcePolicy.Workspace is not { IsEnabled: true, IsDeleted: false } workspace
                || sourcePolicy.MenuItem is not { IsActive: true, IsDeleted: false } item
                || item.WorkspaceId != sourcePolicy.WorkspaceId
            )
            {
                continue;
            }

            if (_landingTargetValidator is not null)
            {
                var validation = await _landingTargetValidator.ValidateWorkspaceEntryForRoleAsync(
                    workspace.Key,
                    $"menu:{item.Slug}",
                    sourceRole.TenantId,
                    clonedPermissionCodes,
                    isSystemRole: false,
                    ct
                );
                if (validation.IsFailure)
                    continue;
            }
            else if (
                !IsInlineClonePolicyCompatible(
                    workspace,
                    item,
                    sourceRole.TenantId,
                    clonedPermissionCodes
                )
            )
            {
                continue;
            }

            var clonedPolicy = RoleWorkspaceEntryPolicy.Create(
                newRole.Id,
                sourcePolicy.WorkspaceId,
                sourcePolicy.MenuItemId,
                sourcePolicy.IsEnforced
            );
            await _roleWorkspaceEntryPolicyRepository.AddAsync(clonedPolicy, ct);
        }
    }

    private static bool IsInlineClonePolicyCompatible(
        WorkspaceEntity workspace,
        MenuItem item,
        Guid? roleTenantId,
        HashSet<string> clonedPermissionCodes
    )
    {
        if (!LandingTargetValidator.IsValidStaticLeafHref(item.Href))
            return false;

        if (
            roleTenantId.HasValue
            && (
                workspace.ContextScope == WorkspaceContextScope.PlatformOnly
                || item.RequiresPlatformContext
            )
        )
        {
            return false;
        }

        if (
            !roleTenantId.HasValue
            && (
                workspace.ContextScope == WorkspaceContextScope.TenantOnly
                || item.RequiresTenantContext
            )
        )
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(workspace.RequiredPermission)
            && !MenuPermissionEvaluator.HasResourceViewPermission(
                workspace.RequiredPermission,
                clonedPermissionCodes
            )
        )
        {
            return false;
        }

        return MenuPermissionEvaluator.HasResourceViewPermission(
            item.Resource,
            clonedPermissionCodes
        );
    }
}
