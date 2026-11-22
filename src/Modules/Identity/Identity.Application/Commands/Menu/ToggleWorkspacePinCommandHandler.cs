using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="ToggleWorkspacePinCommand"/>.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ToggleWorkspacePinCommandHandler
    : IRequestHandler<ToggleWorkspacePinCommand, Result<TogglePinResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer? _l;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="ToggleWorkspacePinCommandHandler"/>.
    /// </summary>
    public ToggleWorkspacePinCommandHandler(
        ICurrentUser currentUser,
        IWorkspaceRepository workspaceRepository,
        IAdminWorkspacePinRepository pinRepository,
        IMenuItemRepository menuItemRepository,
        IIdentityUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        ILocalizer? localizer = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _currentUser = currentUser;
        _workspaceRepository = workspaceRepository;
        _pinRepository = pinRepository;
        _menuItemRepository = menuItemRepository;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Toggles whether a workspace is pinned for the currently authenticated administrator.
    /// </summary>
    public async Task<Result<TogglePinResponse>> Handle(
        ToggleWorkspacePinCommand request,
        CancellationToken ct
    )
    {
        // Guard: must be authenticated as an admin
        if (_currentUser.Id is not Guid adminId)
            return Error.Forbidden(
                "auth.notAuthenticated",
                "You must be authenticated to pin workspaces."
            );

        if (_currentUser.IsImpersonating)
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                ResolveText(
                    "auth.impersonationWriteForbidden",
                    "Pinned workspaces cannot be modified while impersonating another admin."
                )
            );

        // 1. Validate the workspace exists
        var workspace = await _workspaceRepository.GetByKeyAsync(request.WorkspaceKey, ct);
        if (workspace == null)
            return Error.NotFound("workspace.notFound", "Workspace not found.");

        // 2. Access-control check: module workspaces require tenant context, and (if licensed
        //    per-feature) require the tenant to have that feature licensed. Admins cannot pin
        //    workspaces they don't have access to.
        if (workspace.Type == WorkspaceType.Module)
        {
            var tenantId = _currentUser.TenantId;

            // Without tenant context (platform admin before drill-down), all module workspaces
            // are locked — unconditional on FeatureFlag, matching Gate 3 in the other Menu
            // handlers (GetAuthorizedNavigationQueryHandler, BootstrapAdminPinsCommandHandler).
            if (!tenantId.HasValue)
                return Error.Forbidden(
                    "workspace.locked",
                    "You do not have access to this workspace."
                );

            if (!string.IsNullOrEmpty(workspace.FeatureFlag))
            {
                var isUnlocked =
                    _currentUser.IsSystemProtectedAdmin
                    || await _featureChecker.IsEnabledAsync(
                        tenantId.Value,
                        workspace.FeatureFlag,
                        ct
                    );

                if (!isUnlocked)
                    return Error.Forbidden(
                        "workspace.locked",
                        "You do not have access to this workspace."
                    );
            }
        }

        // 2b. Gate 4 + Gate 5 shared permissions (single allocation)
        var adminPermissions = _currentUser.IsSuperAdmin
            ? null // SuperAdmin bypasses both gates — no need to allocate
            : _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 2b. Gate 4: Explicit RequiredPermission check
        //     Admin can't pin a workspace they don't have explicit permission for.
        if (adminPermissions != null && !string.IsNullOrEmpty(workspace.RequiredPermission))
        {
            if (!adminPermissions.Contains(workspace.RequiredPermission))
                return Error.Forbidden(
                    "workspace.accessDenied",
                    "You do not have access to this workspace."
                );
        }

        // 2c. Gate 5: Auto-compute — admin must have ≥ 1 accessible menu item in the workspace.
        //     Prevents pinning a workspace where the admin has permissions for the workspace
        //     itself but zero visible menu items inside it (empty sidebar when clicked).
        if (adminPermissions != null)
        {
            var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);
            var hasAccessibleItem = allMenuItems
                .Where(m => m.WorkspaceId == workspace.Id)
                .Any(m =>
                    string.IsNullOrEmpty(m.Resource)
                    || adminPermissions.Contains($"{m.Resource}.view")
                );
            if (!hasAccessibleItem)
                return Error.Forbidden(
                    "workspace.noAccess",
                    "You do not have access to any items in this workspace."
                );
        }

        // 3. Check current pin state including soft-deleted rows (scoped to current tenant context)
        var tenantContext = _currentUser.TenantId;
        var existingPin = await _pinRepository.GetIncludingDeletedAsync(
            adminId,
            tenantContext,
            workspace.Id,
            ct
        );

        if (existingPin is { IsDeleted: false })
        {
            // Unpin — soft-deleted by BaseDbContext on SaveChangesAsync
            _pinRepository.Remove(existingPin);
            await _unitOfWork.SaveChangesAsync(ct);
            if (_navCacheStampService is not null)
                await _navCacheStampService.BumpUserAsync(adminId, ct);
            return new TogglePinResponse(IsPinned: false, PinSortOrder: null);
        }

        if (existingPin is { IsDeleted: true })
        {
            // Re-pin — reactivate soft-deleted row in place to satisfy unique index
            var reactivateSortOrder = await _pinRepository.GetNextSortOrderAsync(
                adminId,
                tenantContext,
                ct
            );
            existingPin.Reactivate(reactivateSortOrder);
            await _unitOfWork.SaveChangesAsync(ct);
            if (_navCacheStampService is not null)
                await _navCacheStampService.BumpUserAsync(adminId, ct);
            return new TogglePinResponse(IsPinned: true, PinSortOrder: reactivateSortOrder);
        }

        // Pin — get next sort order and create the pin (scoped to tenant context)
        var nextSortOrder = await _pinRepository.GetNextSortOrderAsync(adminId, tenantContext, ct);
        var newPin = AdminWorkspacePin.Create(adminId, tenantContext, workspace.Id, nextSortOrder);

        try
        {
            await _pinRepository.AddAsync(newPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            if (_navCacheStampService is not null)
                await _navCacheStampService.BumpUserAsync(adminId, ct);
        }
        catch (Exception ex) when (IsDuplicateKeyException(ex))
        {
            var existingAfterRace = await _pinRepository.GetAsync(
                adminId,
                tenantContext,
                workspace.Id,
                ct
            );
            return new TogglePinResponse(
                IsPinned: true,
                PinSortOrder: existingAfterRace?.SortOrder
            );
        }

        return new TogglePinResponse(IsPinned: true, PinSortOrder: nextSortOrder);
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

    private string ResolveText(string key, string fallback)
    {
        if (_l is null)
            return fallback;

        var localized = _l[key];
        return
            string.IsNullOrWhiteSpace(localized)
            || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
