using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Role target verification and internal leaf route checks for <see cref="LandingTargetValidator"/>.
/// </summary>
public sealed partial class LandingTargetValidator
{
    private static readonly HashSet<string> GateRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/",
        "/login",
        "/change-password",
        "/activate-workspace",
        "/not-authorized",
        "/api",
    };

    /// <summary>
    /// Validates that <paramref name="href"/> is a safe internal application leaf route.
    /// </summary>
    internal static bool IsValidInternalLeafHref(string? href)
    {
        if (string.IsNullOrWhiteSpace(href) || href.Any(char.IsControl))
            return false;

        var raw = href.Trim();
        if (
            raw.Contains("://", StringComparison.Ordinal)
            || raw.StartsWith("//", StringComparison.Ordinal)
            || raw.StartsWith("/\\", StringComparison.Ordinal)
        )
        {
            return false;
        }

        var normalized = MenuAccessEvaluator.NormalizeRoute(raw);
        if (string.IsNullOrWhiteSpace(normalized) || !normalized.StartsWith('/'))
            return false;

        if (GateRoutes.Contains(normalized))
            return false;

        return !normalized.StartsWith("/login/", StringComparison.OrdinalIgnoreCase)
            && !normalized.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Result<string?>> ValidateWorkspaceForRoleAsync(
        ParsedLandingTarget parsed,
        Guid? roleTenantId,
        HashSet<string>? permissionSet,
        bool isSystemRole,
        CancellationToken ct
    )
    {
        var workspace = await _workspaceRepository.GetByKeyAsync(parsed.Key!, ct);
        if (workspace is null || !workspace.IsEnabled || workspace.IsDeleted)
            return InvalidRoleTargetError();

        if (!IsWorkspaceScopeCompatible(workspace, roleTenantId))
            return ContextMismatchRoleTargetError();

        if (permissionSet is not null && !isSystemRole)
        {
            if (
                !string.IsNullOrWhiteSpace(workspace.RequiredPermission)
                && !MenuPermissionEvaluator.HasResourceViewPermission(
                    workspace.RequiredPermission,
                    permissionSet
                )
            )
            {
                return InvalidRoleTargetError();
            }

            var activeItems = (await _menuItemRepository.GetAllActiveAsync(ct)) ?? [];
            var wsItems = activeItems.Where(m => m.WorkspaceId == workspace.Id).ToList();
            if (wsItems.Count > 0)
            {
                var hasPermittedLeaf = wsItems.Any(item =>
                    IsValidInternalLeafHref(item.Href)
                    && IsMenuItemScopeCompatible(item, roleTenantId)
                    && MenuPermissionEvaluator.HasResourceViewPermission(
                        item.Resource,
                        permissionSet
                    )
                );
                if (!hasPermittedLeaf)
                    return InvalidRoleTargetError();
            }
        }

        return Result.Success<string?>(parsed.NormalizedToken);
    }

    private async Task<Result<string?>> ValidateMenuItemForRoleAsync(
        ParsedLandingTarget parsed,
        Guid? roleTenantId,
        HashSet<string>? permissionSet,
        bool isSystemRole,
        CancellationToken ct
    )
    {
        var item = await _menuItemRepository.GetBySlugAsync(parsed.Key!, ct);
        if (item is null || !item.IsActive || item.IsDeleted || !IsValidInternalLeafHref(item.Href))
        {
            return InvalidRoleTargetError();
        }

        if (!IsMenuItemScopeCompatible(item, roleTenantId))
            return ContextMismatchRoleTargetError();

        if (!IsTenantAllowedByScopeJson(item.TenantScopeJson, roleTenantId))
            return ContextMismatchRoleTargetError();

        if (
            permissionSet is not null
            && !isSystemRole
            && !MenuPermissionEvaluator.HasResourceViewPermission(item.Resource, permissionSet)
        )
        {
            return InvalidRoleTargetError();
        }

        var hierarchyCheck = await ValidateMenuHierarchyAndWorkspaceAsync(
            item,
            roleTenantId,
            permissionSet,
            isSystemRole,
            ct
        );
        if (hierarchyCheck.IsFailure)
            return hierarchyCheck.Error;

        return Result.Success<string?>(parsed.NormalizedToken);
    }

    private static bool IsWorkspaceScopeCompatible(Workspace workspace, Guid? roleTenantId)
    {
        if (roleTenantId.HasValue)
            return workspace.ContextScope != WorkspaceContextScope.PlatformOnly;

        return workspace.ContextScope != WorkspaceContextScope.TenantOnly
            && workspace.Type != WorkspaceType.Module;
    }

    private static bool IsMenuItemScopeCompatible(MenuItem item, Guid? roleTenantId) =>
        roleTenantId.HasValue ? !item.RequiresPlatformContext : !item.RequiresTenantContext;

    private static bool IsTenantAllowedByScopeJson(string? tenantScopeJson, Guid? roleTenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantScopeJson))
            return true;

        try
        {
            var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(tenantScopeJson);
            if (scopedTenants is not { Count: > 0 })
                return true;

            return roleTenantId.HasValue && scopedTenants.Contains(roleTenantId.Value);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Fallback validation when optional <see cref="LandingTargetValidator"/> is omitted in unit tests.
    /// Rejects workspace/menu tokens fail-closed when repository backing is unavailable.
    /// </summary>
    internal static Result<string?> ValidateSyntaxAndEnforcementOnly(
        string? rawTarget,
        bool isLandingEnforced,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(rawTarget))
        {
            return isLandingEnforced
                ? Error.Validation(
                    ErrorCodes.InvalidLandingTarget,
                    ResolveText(
                        l,
                        "role.landingEnforcedRequiresTarget",
                        "Enforced landing requires a specific overview, workspace, or menu target."
                    )
                )
                : Result.Success<string?>(null);
        }

        if (!LandingTargetParser.TryParse(rawTarget, out var parsed))
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.invalidLandingTarget",
                    "Invalid or inaccessible startup landing target."
                )
            );
        }

        if (isLandingEnforced && parsed.Kind is LandingTargetKind.Default or LandingTargetKind.Hub)
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.landingEnforcedRequiresTarget",
                    "Enforced landing requires a specific overview, workspace, or menu target."
                )
            );
        }

        if (parsed.Kind is LandingTargetKind.Workspace or LandingTargetKind.MenuItem)
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.invalidLandingTarget",
                    "Invalid or inaccessible startup landing target."
                )
            );
        }

        return Result.Success<string?>(parsed.NormalizedToken);
    }
}
