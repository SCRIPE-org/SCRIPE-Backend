using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Validates structured startup landing target tokens at write time for Roles and Admin preferences.
/// </summary>
public sealed partial class LandingTargetValidator
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IPermissionRepository? _permissionRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="LandingTargetValidator"/>.
    /// </summary>
    public LandingTargetValidator(
        IMenuItemRepository menuItemRepository,
        IWorkspaceRepository workspaceRepository,
        ILocalizer localizer,
        IAdminPermissionCache? permissionCache = null,
        IPermissionRepository? permissionRepository = null
    )
    {
        _menuItemRepository = menuItemRepository;
        _workspaceRepository = workspaceRepository;
        _l = localizer;
        _permissionCache = permissionCache;
        _permissionRepository = permissionRepository;
    }

    /// <summary>
    /// Validates a landing target policy configured on a Role for creation, update, or cloning.
    /// </summary>
    public async Task<Result<string?>> ValidateForRoleAsync(
        string? rawTarget,
        bool isLandingEnforced,
        Guid? roleTenantId,
        IReadOnlySet<string>? rolePermissionCodes,
        bool isSystemRole,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(rawTarget))
        {
            if (isLandingEnforced)
            {
                return Error.Validation(
                    ErrorCodes.InvalidLandingTarget,
                    ResolveText(
                        _l,
                        "role.landingEnforcedRequiresTarget",
                        "Enforced landing requires a specific overview, workspace, or menu target."
                    )
                );
            }

            return Result.Success<string?>(null);
        }

        if (!LandingTargetParser.TryParse(rawTarget, out var parsed))
            return InvalidRoleTargetError();

        if (isLandingEnforced && parsed.Kind is LandingTargetKind.Default or LandingTargetKind.Hub)
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    _l,
                    "role.landingEnforcedRequiresTarget",
                    "Enforced landing requires a specific overview, workspace, or menu target."
                )
            );
        }

        var permissionSet = rolePermissionCodes is not null
            ? new HashSet<string>(rolePermissionCodes, StringComparer.OrdinalIgnoreCase)
            : null;
        var platformOnlyPermissions = roleTenantId.HasValue
            ? await GetPlatformOnlyPermissionsAsync(ct)
            : EmptyPermissions;

        switch (parsed.Kind)
        {
            case LandingTargetKind.Default:
            case LandingTargetKind.Hub:
                return Result.Success<string?>(parsed.NormalizedToken);

            case LandingTargetKind.Overview:
                if (
                    permissionSet is not null
                    && !isSystemRole
                    && !MenuPermissionEvaluator.HasResourceViewPermission(
                        "dashboard.view",
                        permissionSet
                    )
                )
                {
                    return InvalidRoleTargetError();
                }

                return Result.Success<string?>(parsed.NormalizedToken);

            case LandingTargetKind.Workspace:
                return await ValidateWorkspaceForRoleAsync(
                    parsed,
                    roleTenantId,
                    permissionSet,
                    platformOnlyPermissions,
                    isSystemRole,
                    ct
                );

            case LandingTargetKind.MenuItem:
                return await ValidateMenuItemForRoleAsync(
                    parsed,
                    roleTenantId,
                    permissionSet,
                    platformOnlyPermissions,
                    isSystemRole,
                    ct
                );

            default:
                return InvalidRoleTargetError();
        }
    }

    /// <summary>
    /// Validates a personal startup target preference against the caller's live menu access evaluation.
    /// </summary>
    public Task<Result<string?>> ValidateForAdminPreferenceAsync(
        string? rawTarget,
        MenuAccessEvaluationResult evaluation,
        ILocalizer localizer
    )
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        var l = localizer ?? _l;

        if (!LandingTargetParser.TryParse(rawTarget, out var parsed))
            return Task.FromResult<Result<string?>>(InvalidPreferenceTargetError(l));

        switch (parsed.Kind)
        {
            case LandingTargetKind.Default:
            case LandingTargetKind.Hub:
                return Task.FromResult(Result.Success<string?>(parsed.NormalizedToken));

            case LandingTargetKind.Overview:
                var hasOverviewAccess = evaluation.AuthorizedRoutes.Any(r =>
                    string.Equals(r, "/overview", StringComparison.OrdinalIgnoreCase)
                );
                return Task.FromResult(
                    hasOverviewAccess
                        ? Result.Success<string?>(parsed.NormalizedToken)
                        : InvalidPreferenceTargetError(l)
                );

            case LandingTargetKind.Workspace:
                var workspace = evaluation.Workspaces.FirstOrDefault(w =>
                    string.Equals(w.Workspace.Key, parsed.Key, StringComparison.OrdinalIgnoreCase)
                );
                var wsValid =
                    workspace is not null
                    && workspace.IsIncludedInRail
                    && !workspace.IsLocked
                    && workspace.AccessibleVisibleItemCount > 0;
                return Task.FromResult(
                    wsValid
                        ? Result.Success<string?>(parsed.NormalizedToken)
                        : InvalidPreferenceTargetError(l)
                );

            case LandingTargetKind.MenuItem:
                var menuItem = evaluation.AllEvaluatedItems.FirstOrDefault(e =>
                    string.Equals(e.Item.Slug, parsed.Key, StringComparison.OrdinalIgnoreCase)
                );
                var menuValid =
                    menuItem is not null
                    && menuItem.AccessState == MenuAccessState.Authorized
                    && !menuItem.IsHiddenInSidebar
                    && IsValidInternalLeafHref(menuItem.Item.Href)
                    && (
                        menuItem.OwningWorkspace is null
                        || (
                            evaluation.WorkspaceById.TryGetValue(
                                menuItem.OwningWorkspace.Id,
                                out var ows
                            )
                            && ows.IsIncludedInRail
                            && !ows.IsLocked
                        )
                    );
                return Task.FromResult(
                    menuValid
                        ? Result.Success<string?>(parsed.NormalizedToken)
                        : InvalidPreferenceTargetError(l)
                );

            default:
                return Task.FromResult<Result<string?>>(InvalidPreferenceTargetError(l));
        }
    }

    private Error InvalidRoleTargetError() =>
        Error.Validation(
            ErrorCodes.InvalidLandingTarget,
            ResolveText(
                _l,
                "role.invalidLandingTarget",
                "Invalid or inaccessible startup landing target."
            )
        );

    private Error ContextMismatchOrOpaqueError(Guid? roleTenantId) =>
        roleTenantId.HasValue ? InvalidRoleTargetError() : ContextMismatchRoleTargetError();

    private async Task<IReadOnlySet<string>> GetPlatformOnlyPermissionsAsync(CancellationToken ct)
    {
        if (_permissionCache is not null)
        {
            var cached = await _permissionCache.GetPlatformOnlyPermissionCodesAsync(ct);
            if (cached is { Count: > 0 })
                return cached;
        }

        if (_permissionRepository is not null)
        {
            var codes = await _permissionRepository.GetPlatformOnlyCodesAsync(ct);
            if (codes is { Count: > 0 })
                return new HashSet<string>(codes, StringComparer.OrdinalIgnoreCase);
        }

        return EmptyPermissions;
    }

    private Error ContextMismatchRoleTargetError() =>
        Error.Validation(
            ErrorCodes.InvalidLandingTarget,
            ResolveText(
                _l,
                "role.landingTargetContextMismatch",
                "The selected startup landing target is not available in this role's context."
            )
        );

    private static Error InvalidPreferenceTargetError(ILocalizer l) =>
        Error.Validation(
            ErrorCodes.InvalidLandingTarget,
            ResolveText(
                l,
                "account.invalidStartupTarget",
                "The selected startup destination is invalid or unavailable in your current context."
            )
        );

    private static string ResolveText(ILocalizer l, string key, string fallback)
    {
        var resolved = l[key];
        return string.IsNullOrWhiteSpace(resolved) || resolved == key ? fallback : resolved;
    }
}
