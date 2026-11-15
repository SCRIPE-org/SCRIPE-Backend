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
public sealed partial class GetAuthorizedWorkspacesQueryHandler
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

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedWorkspacesQueryHandler"/>.
    /// </summary>
    /// <param name="workspaceRepository">Repository for retrieving enabled platform and module workspaces.</param>
    /// <param name="menuItemRepository">Repository for retrieving menu item definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="pinRepository">Repository for managing pinned workspaces per administrator.</param>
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

    /// <summary>
    /// Handles <see cref="GetAuthorizedWorkspacesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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

        var unlockedFlags = await ResolveUnlockedFlagsAsync(
            contextFiltered,
            isSuperAdmin,
            hasTenantContext,
            adminTenantId,
            ct
        );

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
            var stub = BuildWorkspaceStub(
                w,
                hasTenantContext,
                isSuperAdmin,
                canManageSubscriptions,
                unlockedFlags,
                adminPermissions,
                allMenuItems,
                pinDict
            );
            if (stub is not null)
                stubs.Add(stub);
        }

        return Result<IReadOnlyList<WorkspaceStub>>.Success((IReadOnlyList<WorkspaceStub>)stubs);
    }
}
