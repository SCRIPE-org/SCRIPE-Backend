using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Per-workspace entry target validation for <see cref="Role"/> policies and
/// administrator workspace entry overrides (<see cref="LandingTargetValidator"/>).
/// </summary>
public sealed partial class LandingTargetValidator
{
    /// <summary>
    /// Validates that <paramref name="href"/> is a safe internal static leaf route (excluding
    /// dynamic template segments such as <c>[id]</c> or <c>{id}</c>).
    /// </summary>
    internal static bool IsValidStaticLeafHref(string? href) =>
        IsValidInternalLeafHref(href)
        && !href!.Contains('[', StringComparison.Ordinal)
        && !href.Contains(']', StringComparison.Ordinal)
        && !href.Contains('{', StringComparison.Ordinal)
        && !href.Contains('}', StringComparison.Ordinal);

    /// <summary>
    /// Validates a <c>menu:&lt;slug&gt;</c> start-page policy binding against <paramref name="workspaceKey"/>
    /// for a specific <see cref="Role"/>, enforcing workspace membership, PBAC, and <c>PlatformOnly</c> rules.
    /// </summary>
    public async Task<
        Result<(Workspace Workspace, MenuItem MenuItem, string NormalizedTarget)>
    > ValidateWorkspaceEntryForRoleAsync(
        string workspaceKey,
        string? rawTarget,
        Guid? roleTenantId,
        IReadOnlySet<string>? rolePermissionCodes,
        bool isSystemRole,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(workspaceKey) || string.IsNullOrWhiteSpace(rawTarget))
            return InvalidRoleTargetError();

        var normalizedWorkspaceKey = workspaceKey.Trim().ToLowerInvariant();
        var workspace = await _workspaceRepository.GetByKeyAsync(normalizedWorkspaceKey, ct);
        if (workspace is null || !workspace.IsEnabled || workspace.IsDeleted)
            return InvalidRoleTargetError();

        if (!IsWorkspaceScopeCompatible(workspace, roleTenantId))
            return ContextMismatchOrOpaqueError(roleTenantId);

        var platformOnlyPermissions = roleTenantId.HasValue
            ? await GetPlatformOnlyPermissionsAsync(ct)
            : EmptyPermissions;
        var permissionSet = isSystemRole
            ? null
            : (
                rolePermissionCodes is not null
                    ? new HashSet<string>(rolePermissionCodes, StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );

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
            && !string.IsNullOrWhiteSpace(workspace.RequiredPermission)
            && !MenuPermissionEvaluator.HasResourceViewPermission(
                workspace.RequiredPermission,
                permissionSet
            )
        )
        {
            return InvalidRoleTargetError();
        }

        if (
            !LandingTargetParser.TryParse(rawTarget, out var parsed)
            || parsed.Kind != LandingTargetKind.MenuItem
            || string.IsNullOrWhiteSpace(parsed.Key)
        )
        {
            return InvalidRoleTargetError();
        }

        var item = await _menuItemRepository.GetBySlugAsync(parsed.Key, ct);
        if (
            item is null
            || !item.IsActive
            || item.IsDeleted
            || item.WorkspaceId != workspace.Id
            || !IsValidStaticLeafHref(item.Href)
        )
        {
            return InvalidRoleTargetError();
        }

        if (!IsMenuItemScopeCompatible(item, roleTenantId))
            return ContextMismatchOrOpaqueError(roleTenantId);

        if (!IsTenantAllowedByScopeJson(item.TenantScopeJson, roleTenantId))
            return ContextMismatchOrOpaqueError(roleTenantId);

        if (
            roleTenantId.HasValue
            && RequiresPlatformOnlyPermission(item.Resource, permissionSet, platformOnlyPermissions)
        )
        {
            return InvalidRoleTargetError();
        }

        if (
            permissionSet is not null
            && !MenuPermissionEvaluator.HasResourceViewPermission(item.Resource, permissionSet)
        )
        {
            return InvalidRoleTargetError();
        }

        var hierarchyCheck = await ValidateMenuHierarchyAndWorkspaceAsync(
            item,
            roleTenantId,
            permissionSet,
            platformOnlyPermissions,
            isSystemRole,
            ct
        );
        if (hierarchyCheck.IsFailure)
            return hierarchyCheck.Error;

        return Result.Success((workspace, item, parsed.NormalizedToken));
    }

    /// <summary>
    /// Validates an administrator's personal per-workspace entry override against the live
    /// evaluated workspace rail and authorized leaf menu items.
    /// </summary>
    public static Result<(
        EvaluatedWorkspace Workspace,
        EvaluatedMenuItem MenuItem,
        string NormalizedTarget
    )> ValidateWorkspaceEntryForAdmin(
        string workspaceKey,
        string? rawTarget,
        MenuAccessEvaluationResult evaluation,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(workspaceKey) || string.IsNullOrWhiteSpace(rawTarget))
            return InvalidPreferenceTargetError(l);

        if (
            !LandingTargetParser.TryParse(rawTarget, out var parsed)
            || parsed.Kind != LandingTargetKind.MenuItem
            || string.IsNullOrWhiteSpace(parsed.Key)
        )
        {
            return InvalidPreferenceTargetError(l);
        }

        var workspace = evaluation.Workspaces.FirstOrDefault(w =>
            string.Equals(w.Workspace.Key, workspaceKey.Trim(), StringComparison.OrdinalIgnoreCase)
        );
        if (
            workspace is null
            || !workspace.IsIncludedInRail
            || workspace.IsLocked
            || workspace.AccessibleVisibleItemCount <= 0
        )
        {
            return InvalidPreferenceTargetError(l);
        }

        var item = evaluation.AllEvaluatedItems.FirstOrDefault(e =>
            string.Equals(e.Item.Slug, parsed.Key, StringComparison.OrdinalIgnoreCase)
        );
        if (
            item is null
            || item.Item.WorkspaceId != workspace.Workspace.Id
            || item.AccessState != MenuAccessState.Authorized
            || item.IsHiddenInSidebar
            || !IsValidStaticLeafHref(item.Item.Href)
        )
        {
            return InvalidPreferenceTargetError(l);
        }

        return Result.Success((workspace, item, parsed.NormalizedToken));
    }
}
