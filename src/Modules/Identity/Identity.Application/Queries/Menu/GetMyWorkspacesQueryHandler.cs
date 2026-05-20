using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns lightweight workspace metadata stubs (no menu items) for all enabled workspaces.
///
/// CHANGED: Now returns ALL workspaces — including module workspaces that the current
/// user does not have access to — with IsLocked=true for inaccessible ones.
/// This lets the frontend primary rail and App Launcher always show the full workspace
/// picture, with locked modules shown as upgrade cards (backend is the authority on licensing).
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

    public GetMyWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureFlagService featureFlagService,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption
    )
    {
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _featureFlagService = featureFlagService;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetMyWorkspacesQuery request,
        CancellationToken ct
    )
    {
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var adminTenantId = _currentUser.TenantId;
        var hasTenantContext = adminTenantId.HasValue;

        // ── Pre-compute module unlock status (hybrid: subscription first, config fallback) ──
        // This async pre-computation is done BEFORE the LINQ Select so the Select stays sync.
        //
        // Priority for each FeatureFlag:
        //   1. IFeatureChecker → live Entitlements subscription (real per-tenant licensing).
        //      When Entitlements module is NOT deployed, NoOpFeatureChecker returns true (no block).
        //   2. IFeatureFlagService → appsettings.json config override (mock/demo/dev).
        // ─────────────────────────────────────────────────────────────────────────────────────
        var moduleWorkspaces = workspaces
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
                // Check 1: subscription-based (IFeatureChecker)
                var bySubscription = await _featureChecker.IsEnabledAsync(adminTenantId!.Value, flag, ct);
                if (bySubscription)
                {
                    unlockedFlags.Add(flag);
                    continue;
                }
                // Check 2: config override (IFeatureFlagService)
                if (_featureFlagService.IsEnabledForTenant(flag, adminTenantId))
                    unlockedFlags.Add(flag);
            }
        }

        // Build stubs for ALL enabled workspaces, setting IsLocked based on hybrid unlock result.
        var stubs = workspaces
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
                    HomeRoute: w.HomeRoute
                );
            })
            .ToList();

        return Result<IReadOnlyList<WorkspaceStub>>.Success((IReadOnlyList<WorkspaceStub>)stubs);
    }
}

