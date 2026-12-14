using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Shared selector and read-only projection helpers for the virtual default workspace pin.
/// Ensures <c>GET</c> navigation queries and <c>POST</c> workspace pin mutations stay consistent
/// without issuing writes on <c>HTTP GET</c>.
/// </summary>
internal static class DefaultPinnedWorkspaceSelector
{
    internal static async Task ProjectVirtualDefaultPinIfFreshAsync(
        MenuAccessEvaluationResult evaluation,
        IDictionary<Guid, int> pinDict,
        Guid? adminId,
        Guid? tenantContext,
        bool isImpersonating,
        IAdminWorkspacePinRepository pinRepository,
        CancellationToken ct
    )
    {
        if (pinDict.Count > 0 || adminId is not Guid freshAdminId || isImpersonating)
            return;

        if (await pinRepository.HasAnyPinsAsync(freshAdminId, tenantContext, ct))
            return;

        var defaultPinnedWorkspace = evaluation
            .Workspaces.Where(w => w.IsIncludedInRail && !w.IsLocked)
            .OrderBy(w => w.Workspace.SortOrder)
            .ThenBy(w => w.Workspace.Key, StringComparer.Ordinal)
            .FirstOrDefault();

        if (defaultPinnedWorkspace is not null)
        {
            pinDict[defaultPinnedWorkspace.Workspace.Id] = 0;
        }
    }

    internal static async Task<WorkspaceEntity?> SelectFirstAccessibleAsync(
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        IEnumerable<string>? permissions,
        Guid? tenantContext,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IFeatureChecker featureChecker,
        bool bypassTenantFeatureGateForSuperAdmin,
        CancellationToken ct
    )
    {
        var workspaces = (await workspaceRepository.GetAllEnabledAsync(ct)) ?? [];
        if (workspaces.Count == 0)
            return null;

        var hasTenantContext = tenantContext.HasValue;
        var bypassesFeatureGate =
            isSystemProtectedAdmin || (bypassTenantFeatureGateForSuperAdmin && isSuperAdmin);
        var adminPermissions = (permissions ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var contextFiltered = workspaces
            .Where(w =>
                w.ContextScope == WorkspaceContextScope.Both
                || (hasTenantContext && w.ContextScope == WorkspaceContextScope.TenantOnly)
                || (!hasTenantContext && w.ContextScope == WorkspaceContextScope.PlatformOnly)
            )
            .ToList();

        var moduleWorkspaces = contextFiltered
            .Where(w => w.Type == WorkspaceType.Module && !string.IsNullOrEmpty(w.FeatureFlag))
            .ToList();

        var unlockedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (bypassesFeatureGate)
        {
            unlockedFlags.UnionWith(moduleWorkspaces.Select(w => w.FeatureFlag!));
        }
        else if (hasTenantContext && moduleWorkspaces.Count > 0)
        {
            var requestedFlags = moduleWorkspaces
                .Select(w => w.FeatureFlag!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var enabledFlags = await featureChecker.GetEnabledFlagsAsync(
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
                    if (await featureChecker.IsEnabledAsync(tenantContext.Value, flag, ct))
                        unlockedFlags.Add(flag);
                }
            }
        }

        IReadOnlyList<MenuItem> allMenuItems =
            isSuperAdmin || isSystemProtectedAdmin
                ? []
                : (await menuItemRepository.GetAllActiveAsync(ct)) ?? [];

        return contextFiltered
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key, StringComparer.Ordinal)
            .FirstOrDefault(w =>
            {
                if (w.Type == WorkspaceType.Module)
                {
                    if (!hasTenantContext)
                        return false;
                    if (
                        !string.IsNullOrEmpty(w.FeatureFlag)
                        && !unlockedFlags.Contains(w.FeatureFlag)
                    )
                        return false;
                }

                if (isSuperAdmin || isSystemProtectedAdmin)
                    return true;

                if (
                    !string.IsNullOrEmpty(w.RequiredPermission)
                    && !adminPermissions.Contains(w.RequiredPermission)
                )
                    return false;

                return allMenuItems
                    .Where(m => m.WorkspaceId == w.Id)
                    .Any(m =>
                        string.IsNullOrEmpty(m.Resource)
                        || adminPermissions.Contains($"{m.Resource}.view")
                    );
            });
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
