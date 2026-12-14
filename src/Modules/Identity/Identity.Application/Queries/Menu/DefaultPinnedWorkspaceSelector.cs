using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Shared selector and read-only projection helpers for the virtual default workspace pin.
/// Reuses <see cref="IMenuAccessEvaluationService"/> / <see cref="MenuAccessEvaluationLoader"/>
/// so <c>GET</c> navigation queries and <c>POST</c> workspace pin mutations select the exact same
/// virtual default without issuing writes on <c>HTTP GET</c>.
/// </summary>
internal static class DefaultPinnedWorkspaceSelector
{
    internal static WorkspaceEntity? SelectVirtualDefaultWorkspace(
        MenuAccessEvaluationResult evaluation
    ) =>
        evaluation
            .Workspaces.Where(w => w.IsIncludedInRail && !w.IsLocked)
            .OrderBy(w => w.Workspace.SortOrder)
            .ThenBy(w => w.Workspace.Key, StringComparer.Ordinal)
            .Select(w => w.Workspace)
            .FirstOrDefault();

    internal static async Task<Dictionary<Guid, int>> ResolvePinsWithVirtualDefaultAsync(
        MenuAccessEvaluationResult evaluation,
        Guid? adminId,
        Guid? tenantContext,
        bool isImpersonating,
        IAdminWorkspacePinRepository pinRepository,
        CancellationToken ct
    )
    {
        if (adminId is not Guid freshAdminId)
            return [];

        Dictionary<Guid, int> pinDict;
        bool hasAnyPinHistory;

        var snapshot = await pinRepository.GetSnapshotForAdminAsync(
            freshAdminId,
            tenantContext,
            ct
        );
        if (snapshot is not null)
        {
            pinDict = snapshot.ActivePins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
            hasAnyPinHistory = snapshot.HasAnyPinHistory;
        }
        else
        {
            var pins = (await pinRepository.GetByAdminIdAsync(freshAdminId, tenantContext, ct))
                ?? [];
            pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
            hasAnyPinHistory =
                pinDict.Count > 0
                || await pinRepository.HasAnyPinsAsync(freshAdminId, tenantContext, ct);
        }

        if (pinDict.Count == 0 && !isImpersonating && !hasAnyPinHistory)
        {
            var defaultPinnedWorkspace = SelectVirtualDefaultWorkspace(evaluation);
            if (defaultPinnedWorkspace is not null)
            {
                pinDict[defaultPinnedWorkspace.Id] = 0;
            }
        }

        return pinDict;
    }

    internal static async Task<WorkspaceEntity?> ResolveVirtualDefaultAsync(
        IMenuAccessEvaluationService? menuEvaluationService,
        Guid? adminId,
        Guid? tenantContext,
        Guid? claimTenantId,
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        IEnumerable<string>? permissions,
        bool isMembershipContext,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IFeatureChecker featureChecker,
        CancellationToken ct
    )
    {
        var evaluation = menuEvaluationService is not null
            ? await menuEvaluationService.EvaluateForCurrentUserAsync(ct)
            : await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
                adminId: adminId,
                effectiveTenantId: tenantContext,
                claimTenantId: claimTenantId ?? tenantContext,
                isSuperAdmin: isSuperAdmin,
                isSystemProtectedAdmin: isSystemProtectedAdmin,
                permissions: permissions ?? [],
                menuItemRepository: menuItemRepository,
                workspaceRepository: workspaceRepository,
                featureChecker: featureChecker,
                roleMenuItemRepository: null,
                overrideRepository: null,
                adminRepository: null,
                permissionCache: null,
                evaluator: null,
                ct: ct,
                isMembershipContext: isMembershipContext
            );

        return SelectVirtualDefaultWorkspace(evaluation);
    }

    internal static bool IsDuplicateKeyException(Exception ex)
    {
        var current = ex;
        while (current is not null)
        {
            var msg = current.Message;
            if (
                msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("unique", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("IX_AdminWorkspacePins", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }

            current = current.InnerException;
        }

        return false;
    }
}
