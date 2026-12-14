using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Handler for BootstrapAdminPinsCommand.
///
/// Auto-pins the admin's first ACCESSIBLE workspace if they have no pins in the current
/// tenant context. Uses the 5-gate visibility pipeline to determine which workspace is
/// first — a CRM-only admin auto-pins CRM, not the admin workspace they can't see.
/// Pins are bootstrapped per-context (platform-level and per-tenant),
/// so the first drill into a new tenant auto-creates the workspace pin for that context.
/// Idempotent — safe to call on every login (no-op when pins already exist for this context).
/// Race-condition safe — unique index prevents duplicate pins; DbUpdateException is swallowed.
///
/// Returns true if a pin was created, false if the admin already had pins (no-op).
/// </summary>
public sealed class BootstrapAdminPinsCommandHandler
    : IRequestHandler<BootstrapAdminPinsCommand, Result<bool>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of the <see cref="BootstrapAdminPinsCommandHandler"/> class.
    /// </summary>
    public BootstrapAdminPinsCommandHandler(
        ICurrentUser currentUser,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IAdminWorkspacePinRepository pinRepository,
        IIdentityUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _currentUser = currentUser;
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _pinRepository = pinRepository;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Handles the bootstrap admin pins operation.
    /// </summary>
    public async Task<Result<bool>> Handle(BootstrapAdminPinsCommand request, CancellationToken ct)
    {
        // Must be authenticated
        if (_currentUser.Id is not Guid adminId)
            return false; // Anonymous — nothing to bootstrap

        // Impersonation sessions are strictly read-only for persisted admin workspace pins
        if (_currentUser.IsImpersonating)
            return false;

        // Fast-path: admin already has pins for this context → no-op
        var tenantContext = _currentUser.TenantId;
        var hasExisting = await _pinRepository.HasAnyPinsAsync(adminId, tenantContext, ct);
        if (hasExisting)
            return false;

        // Find the first accessible workspace for the current admin
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var hasTenantContext = tenantContext.HasValue;
        var isSuperAdmin = _currentUser.IsSuperAdmin;
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Context-scope filtering (Gate 2)
        var contextFiltered = workspaces
            .Where(w =>
                w.ContextScope == WorkspaceContextScope.Both
                || (hasTenantContext && w.ContextScope == WorkspaceContextScope.TenantOnly)
                || (!hasTenantContext && w.ContextScope == WorkspaceContextScope.PlatformOnly)
            )
            .ToList();

        // Gate 3 prep: Pre-compute module unlock status from Entitlements-owned feature definitions
        var moduleWorkspaces = contextFiltered
            .Where(w => w.Type == WorkspaceType.Module && !string.IsNullOrEmpty(w.FeatureFlag))
            .ToList();

        var unlockedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (isSuperAdmin)
        {
            unlockedFlags.UnionWith(moduleWorkspaces.Select(w => w.FeatureFlag!));
        }
        else if (hasTenantContext && moduleWorkspaces.Count > 0)
        {
            var requestedFlags = moduleWorkspaces
                .Select(w => w.FeatureFlag!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var enabledFlags = await _featureChecker.GetEnabledFlagsAsync(
                tenantContext!.Value,
                requestedFlags,
                ct
            );
            if (enabledFlags is ISet<string>)
            {
                unlockedFlags.UnionWith(enabledFlags);
            }
            else
            {
                foreach (var flag in requestedFlags)
                {
                    if (await _featureChecker.IsEnabledAsync(tenantContext.Value, flag, ct))
                        unlockedFlags.Add(flag);
                }
            }
        }

        // For Gate 5 auto-compute, load menu items (skip for SuperAdmin)
        IReadOnlyList<MenuItem> allMenuItems = isSuperAdmin
            ? []
            : await _menuItemRepository.GetAllActiveAsync(ct);

        // Find first workspace passing Gate 3 + Gate 4 + Gate 5
        var firstAccessible = contextFiltered
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key)
            .FirstOrDefault(w =>
            {
                // Gate 3: FeatureFlag — skip locked module workspaces. Applies to every
                // admin including SuperAdmin: a platform admin outside a tenant should
                // never auto-pin a tenant-only module just because they're SuperAdmin.
                var isModuleWs = w.Type == WorkspaceType.Module;
                if (isModuleWs)
                {
                    if (!hasTenantContext)
                        return false; // All modules locked without tenant
                    if (
                        !string.IsNullOrEmpty(w.FeatureFlag)
                        && !unlockedFlags.Contains(w.FeatureFlag)
                    )
                        return false; // Module not licensed
                }

                // SuperAdmin bypasses the remaining permission gates (4/5).
                if (isSuperAdmin)
                    return true;

                // Gate 4: RequiredPermission
                if (
                    !string.IsNullOrEmpty(w.RequiredPermission)
                    && !adminPermissions.Contains(w.RequiredPermission)
                )
                    return false;

                // Gate 5: Auto-compute — ≥ 1 accessible menu item
                var wsMenuItems = allMenuItems.Where(m => m.WorkspaceId == w.Id).ToList();
                return wsMenuItems.Any(m =>
                    string.IsNullOrEmpty(m.Resource)
                    || adminPermissions.Contains($"{m.Resource}.view")
                );
            });

        if (firstAccessible == null)
            return false; // No accessible workspace — nothing to pin

        var newPin = AdminWorkspacePin.Create(
            adminId,
            tenantContext,
            firstAccessible.Id,
            sortOrder: 0
        );

        try
        {
            await _pinRepository.AddAsync(newPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var stampService = _navCacheStampService
                ?? (
                    _cacheService is not null
                        ? new NavigationCacheStampService(_cacheService)
                        : null
                );
            if (stampService is not null)
            {
                await stampService.BumpUserAsync(adminId, ct);
            }

            return true;
        }
        catch (Exception ex) when (IsDuplicateKeyException(ex))
        {
            // Race condition swallowed — pin was created by a concurrent request.
            return false;
        }
    }

    /// <summary>
    /// Returns true if the exception (or any InnerException in its chain) indicates
    /// a unique/primary-key constraint violation.
    ///
    /// EF Core wraps the provider exception inside DbUpdateException, so the
    /// unique-key keywords live in InnerException.Message (SqlException, NpgsqlException,
    /// OracleException) — NOT in the outer DbUpdateException.Message which always
    /// says "An error occurred while saving the entity changes".
    /// </summary>
    private static bool IsDuplicateKeyException(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            var msg = current.Message;
            if (
                msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("unique", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("IX_AdminWorkspacePins", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
            )
                return true;
            current = current.InnerException;
        }
        return false;
    }
}
