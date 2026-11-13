using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns lightweight workspace metadata stubs (no menu items) for all enabled workspaces.
///
/// Implements the 5-Gate Workspace Visibility Pipeline:
///   Gate 1: IsEnabled (handled by repository — GetAllEnabledAsync)
///   Gate 2: ContextScope (Both / PlatformOnly / TenantOnly)
///   Gate 3: FeatureFlag (licensing) — locked workspaces only shown to billing-capable admins
///   Gate 4: RequiredPermission (explicit workspace-level permission)
///   Gate 5: Auto-Compute (admin has ≥ 1 permission for any menu item inside workspace)
///
/// SuperAdmin bypasses Gates 4–5 (permission-based). Gates 2–3 (context scope,
/// tenant-context licensing) apply to every admin — a platform admin only sees
/// tenant-only/Module workspaces by actually drilling into a tenant.
/// </summary>
public sealed class GetAuthorizedWorkspacesQueryHandler
    : IRequestHandler<GetAuthorizedWorkspacesQuery, Result<IReadOnlyList<WorkspaceStub>>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminWorkspacePinRepository _pinRepository;

    // Permissions that indicate the admin can manage subscriptions/upgrades.
    // Only admins with one of these see locked (unlicensed) workspaces.
    private static readonly HashSet<string> SubscriptionManagementPermissions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "subscriptions.manage",
        "subscriptions.assign",
        "editions.assign",
        "billing.manage",
    };

    public GetAuthorizedWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IAdminWorkspacePinRepository pinRepository
    )
    {
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
    }

    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetAuthorizedWorkspacesQuery request,
        CancellationToken ct
    )
    {
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var hasTenantContext = adminTenantId.HasValue;
        var isSuperAdmin = _currentUser.IsSuperAdmin;
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // ── Gate 2: Context Scope Filtering ────────────────────────────────────────────
        // Can this admin manage subscriptions? (determines locked workspace visibility)
        var canManageSubscriptions =
            isSuperAdmin
            || adminPermissions.Any(p => SubscriptionManagementPermissions.Contains(p));

        var contextFiltered = workspaces
            .Where(w =>
                w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.Both
                || (
                    hasTenantContext
                    && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly
                )
                || (
                    !hasTenantContext
                    && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.PlatformOnly
                )
                || (
                    !hasTenantContext
                    && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly
                    && w.Type == Identity.Domain.Entities.WorkspaceType.Module
                    && canManageSubscriptions
                )
            )
            .ToList();

        // ── Gate 3 prep: Pre-compute module unlock status ──────────────────────────────
        var moduleWorkspaces = contextFiltered
            .Where(w =>
                w.Type == Identity.Domain.Entities.WorkspaceType.Module
                && !string.IsNullOrEmpty(w.FeatureFlag)
            )
            .ToList();

        var unlockedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (isSuperAdmin)
        {
            unlockedFlags.UnionWith(moduleWorkspaces.Select(w => w.FeatureFlag!));
        }
        else if (hasTenantContext)
        {
            foreach (var mw in moduleWorkspaces)
            {
                var flag = mw.FeatureFlag!;
                if (await _featureChecker.IsEnabledAsync(adminTenantId!.Value, flag, ct))
                    unlockedFlags.Add(flag);
            }
        }

        // ── Gate 5 prep: Load all active menu items for auto-compute ───────────────────
        // Loaded for ALL admins: SuperAdmin needs it for accurate item counts,
        // non-SuperAdmin needs it for visibility checks.
        IReadOnlyList<Identity.Domain.Entities.MenuItem> allMenuItems =
            await _menuItemRepository.GetAllActiveAsync(ct);

        // ── Fetch Pins ────────────────────────────────────────────────────────────────
        IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin> pins =
            Array.Empty<Identity.Domain.Entities.AdminWorkspacePin>();
        if (_currentUser.Id is Guid adminId)
            pins = await _pinRepository.GetByAdminIdAsync(adminId, adminTenantId, ct);

        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);

        // ── Apply 5-Gate Pipeline ─────────────────────────────────────────────────────
        var stubs = new List<WorkspaceStub>();

        foreach (var w in contextFiltered.OrderBy(w => w.SortOrder).ThenBy(w => w.Key))
        {
            var isModuleWs = w.Type == Identity.Domain.Entities.WorkspaceType.Module;

            // ── Gate 3: FeatureFlag (licensing) ─────────────────────────────────────
            bool isLocked;
            string lockReason = "None";
            if (!isModuleWs)
            {
                isLocked = false;
            }
            else if (!hasTenantContext)
            {
                isLocked = true;
                lockReason = "TenantContextRequired";
            }
            else if (string.IsNullOrEmpty(w.FeatureFlag))
            {
                isLocked = false;
            }
            else
            {
                isLocked = !unlockedFlags.Contains(w.FeatureFlag);
                if (isLocked)
                {
                    lockReason = "SubscriptionRequired";
                }
            }

            // Gate 3 visibility: locked workspaces only shown to billing-capable admins
            if (isLocked && !canManageSubscriptions)
                continue; // Hide locked workspaces from operators — they can't upgrade

            // ── Gate 4: Explicit RequiredPermission ─────────────────────────────────
            if (!isSuperAdmin && !string.IsNullOrEmpty(w.RequiredPermission))
            {
                if (!adminPermissions.Contains(w.RequiredPermission))
                    continue; // Skip — admin lacks explicit workspace permission
            }

            // ── Gate 5: Auto-Compute (menu item access) ────────────────────────────
            // For unlocked workspaces, check that the admin has ≥ 1 permission for any
            // menu item inside the workspace. Locked workspaces skip this (no menu items).
            var accessibleItemCount = 0;
            if (!isLocked)
            {
                var wsMenuItems = allMenuItems.Where(m => m.WorkspaceId == w.Id).ToList();

                // Only count LEAF items (those with a navigable Href) to match
                // the JIT path's CountAllMenuItems(pruned) which excludes structural
                // group headers. This prevents visible count flicker on Hub cards.
                var leafItems = wsMenuItems.Where(m => !string.IsNullOrEmpty(m.Href)).ToList();

                if (isSuperAdmin)
                {
                    // SuperAdmin has access to everything — count leaf items
                    accessibleItemCount = leafItems.Count;
                }
                else
                {
                    accessibleItemCount = leafItems.Count(m =>
                        string.IsNullOrEmpty(m.Resource)
                        || // No resource = always visible
                        MenuPermissionEvaluator.HasResourceViewPermission(
                            m.Resource,
                            adminPermissions
                        )
                    );
                    if (accessibleItemCount == 0)
                        continue; // Skip — zero accessible menu items in this workspace
                }
            }

            stubs.Add(
                new WorkspaceStub(
                    WorkspaceId: _idEncryption.Encrypt(w.Id),
                    WorkspaceKey: w.Key,
                    WorkspaceNameEn: w.NameEn,
                    WorkspaceNameAr: w.NameAr,
                    WorkspaceIcon: w.Icon,
                    WorkspaceSortOrder: w.SortOrder,
                    ColorHue: w.ColorHue,
                    ColorChroma: w.ColorChroma,
                    WorkspaceType: w.Type.ToString(),
                    IsLocked: isLocked,
                    ContextScope: w.ContextScope.ToString(),
                    HomeRoute: w.HomeRoute,
                    PlatformHomeRoute: w.PlatformHomeRoute,
                    IsPinned: pinDict.ContainsKey(w.Id),
                    PinSortOrder: pinDict.TryGetValue(w.Id, out var order) ? order : null,
                    AccessibleItemCount: accessibleItemCount,
                    LockReason: lockReason
                )
            );
        }

        return Result<IReadOnlyList<WorkspaceStub>>.Success((IReadOnlyList<WorkspaceStub>)stubs);
    }
}
