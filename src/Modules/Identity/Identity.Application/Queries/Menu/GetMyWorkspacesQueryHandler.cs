using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns lightweight workspace metadata stubs (no menu items) for all enabled workspaces.
///
/// CHANGED: Now returns workspaces filtered by the current context scope (Both/PlatformOnly/TenantOnly).
/// Module workspaces that the current user does not have a license for are included with IsLocked=true.
/// This lets the frontend primary rail and App Launcher show the correct workspace picture per context.
///
/// Called by the NavigationProvider on login to populate the primary rail workspace switcher.
/// </summary>
public sealed class GetMyWorkspacesQueryHandler
    : IRequestHandler<GetMyWorkspacesQuery, Result<IReadOnlyList<WorkspaceStub>>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureFlagService _featureFlagService;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminWorkspacePinRepository _pinRepository;

    public GetMyWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureFlagService featureFlagService,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IAdminWorkspacePinRepository pinRepository
    )
    {
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _featureFlagService = featureFlagService;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
    }

    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetMyWorkspacesQuery request,
        CancellationToken ct
    )
    {
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var adminTenantId = _currentUser.TenantId;
        var hasTenantContext = adminTenantId.HasValue;

        // ── Context Scope Filtering ───────────────────────────────────────────────────
        // Only return workspaces appropriate for the current context:
        //   Platform (no tenant): Both + PlatformOnly
        //   Tenant (drilled/native): Both + TenantOnly
        // This prevents module workspaces from appearing at platform level and vice versa.
        var contextFiltered = workspaces.Where(w =>
            w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.Both ||
            (hasTenantContext && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly) ||
            (!hasTenantContext && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.PlatformOnly)
        ).ToList();

        // ── Pre-compute module unlock status ─────────────────────────────────────────────
        // Priority (IMPORTANT — order matters because NoOpFeatureChecker always returns true):
        //   1. IFeatureFlagService (config) — checked FIRST as explicit admin intent.
        //      appsettings.json FeatureFlags section controls mock/demo/dev overrides.
        //      Enabled: true  → always unlocked (demo module)
        //      Enabled: false → always locked   (upgrade CTA)
        //   2. IFeatureChecker (subscription) — checked SECOND for real Entitlements licensing.
        //      When Entitlements module is NOT deployed, NoOpFeatureChecker returns true for ALL
        //      features — which is correct (no licensing enforcement without Entitlements).
        //      When Entitlements IS deployed, its IFeatureChecker replaces the NoOp.
        // ─────────────────────────────────────────────────────────────────────────────────────
        var moduleWorkspaces = contextFiltered
            .Where(w => w.Type == Identity.Domain.Entities.WorkspaceType.Module
                        && !string.IsNullOrEmpty(w.FeatureFlag))
            .ToList();

        // HashSet of FeatureFlags that are unlocked for this request.
        // Only computed when there is a tenant context (no point checking when all modules are locked anyway).
        var unlockedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (hasTenantContext)
        {
            foreach (var mw in moduleWorkspaces)
            {
                var flag = mw.FeatureFlag!;
                // Check 1: Config override (explicit admin decision — takes highest priority)
                if (_featureFlagService.IsEnabledForTenant(flag, adminTenantId))
                {
                    unlockedFlags.Add(flag);
                    continue;
                }
                // Check 2: Subscription-based (real Entitlements licensing, NoOp = all allowed)
                var bySubscription = await _featureChecker.IsEnabledAsync(adminTenantId!.Value, flag, ct);
                if (bySubscription)
                    unlockedFlags.Add(flag);
            }
        }

        // ── Fetch Pins ───────────────────────────────────────────────────────────────
        // Pure read — bootstrap is handled by BootstrapAdminPinsCommand (called at login).
        // _currentUser.Id is Guid? — guard against unauthenticated edge case.
        IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin> pins =
            Array.Empty<Identity.Domain.Entities.AdminWorkspacePin>();
        if (_currentUser.Id is Guid adminId)
            pins = await _pinRepository.GetByAdminIdAsync(adminId, adminTenantId, ct);

        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
        // ─────────────────────────────────────────────────────────────────────────────

        // Build stubs for ALL enabled workspaces, setting IsLocked based on hybrid unlock result.
        var stubs = contextFiltered
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key)
            .Select(w =>
            {
                var isModuleWs = w.Type == Identity.Domain.Entities.WorkspaceType.Module;

                bool isLocked;
                if (!isModuleWs)
                {
                    // Admin workspaces are always accessible
                    isLocked = false;
                }
                else if (!hasTenantContext)
                {
                    // No tenant context — all module workspaces are locked (SuperAdmin pre-drill-down)
                    isLocked = true;
                }
                else if (string.IsNullOrEmpty(w.FeatureFlag))
                {
                    // Module with no FeatureFlag — free/always-available module
                    isLocked = false;
                }
                else
                {
                    // Use pre-computed hybrid unlock result
                    isLocked = !unlockedFlags.Contains(w.FeatureFlag);
                }

                return new WorkspaceStub(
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
                    PinSortOrder: pinDict.TryGetValue(w.Id, out var order) ? order : null
                );
            })
            .ToList();

        return Result<IReadOnlyList<WorkspaceStub>>.Success((IReadOnlyList<WorkspaceStub>)stubs);
    }
}

