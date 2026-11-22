using Core.Application.Common;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Parent-chain inheritance and workspace compatibility checks for <see cref="LandingTargetValidator"/>.
/// </summary>
public sealed partial class LandingTargetValidator
{
    private async Task<Result<string?>> ValidateMenuHierarchyAndWorkspaceAsync(
        MenuItem item,
        Guid? roleTenantId,
        HashSet<string>? permissionSet,
        IReadOnlySet<string> platformOnlyPermissions,
        bool isSystemRole,
        CancellationToken ct
    )
    {
        var leafWorkspace =
            item.Workspace
            ?? (
                item.WorkspaceId.HasValue
                    ? await _workspaceRepository.GetByIdAsync(item.WorkspaceId.Value, ct)
                    : null
            );

        if (leafWorkspace is not null)
        {
            var leafWsCheck = ValidateWorkspaceNodeForRole(
                leafWorkspace,
                roleTenantId,
                permissionSet,
                platformOnlyPermissions,
                isSystemRole
            );
            if (leafWsCheck is not null)
                return leafWsCheck;
        }

        var visited = new HashSet<Guid> { item.Id };
        var current = item;

        while (current.ParentMenuItemId is Guid parentId && parentId != Guid.Empty)
        {
            if (!visited.Add(parentId))
                return InvalidRoleTargetError();

            var parent = await ResolveAncestorMenuItemAsync(current, parentId, ct);
            if (parent is null || !parent.IsActive || parent.IsDeleted)
                return InvalidRoleTargetError();

            if (!IsMenuItemScopeCompatible(parent, roleTenantId))
                return ContextMismatchOrOpaqueError(roleTenantId);

            if (!IsTenantAllowedByScopeJson(parent.TenantScopeJson, roleTenantId))
                return ContextMismatchOrOpaqueError(roleTenantId);

            if (
                roleTenantId.HasValue
                && RequiresPlatformOnlyPermission(
                    parent.Resource,
                    permissionSet,
                    platformOnlyPermissions
                )
            )
            {
                return InvalidRoleTargetError();
            }

            if (
                permissionSet is not null
                && !isSystemRole
                && !MenuPermissionEvaluator.HasResourceViewPermission(
                    parent.Resource,
                    permissionSet
                )
            )
            {
                return InvalidRoleTargetError();
            }

            if (
                parent.Workspace is not null
                || (parent.WorkspaceId.HasValue && parent.WorkspaceId != item.WorkspaceId)
            )
            {
                var parentWorkspace =
                    parent.Workspace
                    ?? await _workspaceRepository.GetByIdAsync(parent.WorkspaceId!.Value, ct);
                if (parentWorkspace is not null)
                {
                    var parentWsCheck = ValidateWorkspaceNodeForRole(
                        parentWorkspace,
                        roleTenantId,
                        permissionSet,
                        platformOnlyPermissions,
                        isSystemRole
                    );
                    if (parentWsCheck is not null)
                        return parentWsCheck;
                }
            }

            current = parent;
        }

        return Result.Success<string?>(null);
    }

    private async Task<MenuItem?> ResolveAncestorMenuItemAsync(
        MenuItem child,
        Guid parentId,
        CancellationToken ct
    )
    {
        if (child.ParentMenuItem is { } navParent && navParent.Id == parentId)
            return navParent;

        var byId = await _menuItemRepository.GetByIdAsync(parentId, ct);
        if (byId is not null)
            return byId;

        var activeItems = await _menuItemRepository.GetAllActiveAsync(ct);
        return activeItems?.FirstOrDefault(m => m.Id == parentId);
    }

    private Error? ValidateWorkspaceNodeForRole(
        Workspace workspace,
        Guid? roleTenantId,
        HashSet<string>? permissionSet,
        IReadOnlySet<string> platformOnlyPermissions,
        bool isSystemRole
    )
    {
        if (!workspace.IsEnabled || workspace.IsDeleted)
            return InvalidRoleTargetError();

        if (!IsWorkspaceScopeCompatible(workspace, roleTenantId))
            return ContextMismatchOrOpaqueError(roleTenantId);

        if (
            roleTenantId.HasValue
            && RequiresPlatformOnlyPermission(
                workspace.RequiredPermission,
                permissionSet,
                platformOnlyPermissions
            )
        )
        {
            return InvalidRoleTargetError();
        }

        if (
            permissionSet is not null
            && !isSystemRole
            && !string.IsNullOrWhiteSpace(workspace.RequiredPermission)
            && !MenuPermissionEvaluator.HasResourceViewPermission(
                workspace.RequiredPermission,
                permissionSet
            )
        )
        {
            return InvalidRoleTargetError();
        }

        return null;
    }
}
