using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

public static partial class WorkspaceSeeder
{
    private static bool ReconcileExistingWorkspace(
        Workspace existing,
        WorkspaceDefinition def,
        DateTime now
    )
    {
        var changed = false;

        if (existing.NameEn != def.NameEn)
        {
            existing.NameEn = def.NameEn;
            changed = true;
        }
        if (existing.NameAr != def.NameAr)
        {
            existing.NameAr = def.NameAr;
            changed = true;
        }
        if (existing.Icon != def.Icon)
        {
            existing.Icon = def.Icon;
            changed = true;
        }
        if (existing.SortOrder != def.SortOrder)
        {
            existing.SortOrder = def.SortOrder;
            changed = true;
        }
        if (def.ColorHue.HasValue && existing.ColorHue != def.ColorHue)
        {
            existing.ColorHue = def.ColorHue;
            changed = true;
        }
        if (def.ColorChroma.HasValue && existing.ColorChroma != def.ColorChroma)
        {
            existing.ColorChroma = def.ColorChroma;
            changed = true;
        }

        var targetType =
            def.Type == Core.Application.Abstractions.Seeding.WorkspaceType.Module
                ? Identity.Domain.Entities.WorkspaceType.Module
                : Identity.Domain.Entities.WorkspaceType.Admin;
        if (existing.Type != targetType)
        {
            existing.Type = targetType;
            changed = true;
        }

        if (existing.FeatureFlag != def.FeatureFlag)
        {
            existing.FeatureFlag = def.FeatureFlag;
            changed = true;
        }
        if (existing.HomeRoute != def.HomeRoute)
        {
            existing.HomeRoute = def.HomeRoute;
            changed = true;
        }
        if (existing.PlatformHomeRoute != def.PlatformHomeRoute)
        {
            existing.PlatformHomeRoute = def.PlatformHomeRoute;
            changed = true;
        }
        if (existing.RequiredPermission != def.RequiredPermission)
        {
            existing.RequiredPermission = def.RequiredPermission;
            changed = true;
        }

        var targetScope = (Identity.Domain.Entities.WorkspaceContextScope)(int)def.ContextScope;
        if (existing.ContextScope != targetScope)
        {
            existing.ContextScope = targetScope;
            changed = true;
        }
        if (!existing.IsActive)
        {
            existing.IsActive = true;
            changed = true;
        }
        if (existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            changed = true;
        }
        if (changed)
        {
            existing.ModifiedAt = now;
        }

        return changed;
    }

    private static Workspace CreateWorkspace(WorkspaceDefinition def, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = def.Key,
            NameEn = def.NameEn,
            NameAr = def.NameAr,
            Icon = def.Icon,
            SortOrder = def.SortOrder,
            Type =
                def.Type == Core.Application.Abstractions.Seeding.WorkspaceType.Module
                    ? Identity.Domain.Entities.WorkspaceType.Module
                    : Identity.Domain.Entities.WorkspaceType.Admin,
            IsSystem = true,
            IsEnabled = true,
            IsActive = true,
            IsDeleted = false,
            ColorHue = def.ColorHue,
            ColorChroma = def.ColorChroma,
            FeatureFlag = def.FeatureFlag,
            HomeRoute = def.HomeRoute,
            PlatformHomeRoute = def.PlatformHomeRoute,
            ContextScope = (Identity.Domain.Entities.WorkspaceContextScope)(int)def.ContextScope,
            RequiredPermission = def.RequiredPermission,
            CreatedAt = now,
        };

    private static bool TryFindOldWorkspace(
        IReadOnlyList<string> oldKeys,
        Dictionary<string, Workspace> existingByKey,
        out Workspace? match
    )
    {
        foreach (var oldKey in oldKeys)
        {
            if (existingByKey.TryGetValue(oldKey, out match) && match.IsSystem)
            {
                return true;
            }
        }

        match = null;
        return false;
    }

    private static async Task<int> MergeAndRetireOldWorkspacesAsync(
        IdentityDbContext context,
        IReadOnlyList<string> oldKeys,
        Workspace target,
        Dictionary<string, Workspace> existingByKey,
        DateTime now,
        CancellationToken ct
    )
    {
        var retired = 0;
        foreach (var oldKey in oldKeys)
        {
            if (
                string.Equals(oldKey, target.Key, StringComparison.OrdinalIgnoreCase)
                || !existingByKey.TryGetValue(oldKey, out var oldWs)
                || !oldWs.IsSystem
                || oldWs.Id == target.Id
            )
            {
                continue;
            }

            var childMenus = await context
                .MenuItems.IgnoreQueryFilters()
                .Where(m => m.WorkspaceId == oldWs.Id && !m.IsDeleted)
                .ToListAsync(ct);

            foreach (var menu in childMenus)
            {
                menu.WorkspaceId = target.Id;
                menu.ModifiedAt = now;
            }

            if (!oldWs.IsDeleted || oldWs.IsActive)
            {
                oldWs.IsActive = false;
                oldWs.IsEnabled = false;
                oldWs.IsDeleted = true;
                oldWs.DeletedAt = now;
                oldWs.ModifiedAt = now;
                retired++;
            }
        }

        return retired;
    }

    private static async Task<int> ReconcileOrphanWorkspacesAsync(
        IdentityDbContext context,
        List<Workspace> existingWorkspaces,
        HashSet<string> activeKeys,
        bool pruneOrphans,
        DateTime now,
        ILogger logger,
        CancellationToken ct
    )
    {
        var orphans = existingWorkspaces
            .Where(w => w.IsSystem && !w.IsDeleted && !activeKeys.Contains(w.Key))
            .ToList();

        if (orphans.Count == 0)
        {
            return 0;
        }

        if (!pruneOrphans)
        {
            logger.LogWarning(
                "WorkspaceSeeder: {Count} orphaned system workspace(s) absent from providers: {Keys}",
                orphans.Count,
                string.Join(", ", orphans.Select(o => o.Key).Take(20))
            );
            return 0;
        }

        var orphanIds = orphans.Select(o => o.Id).ToHashSet();
        foreach (var orphan in orphans)
        {
            orphan.IsActive = false;
            orphan.IsEnabled = false;
            orphan.IsDeleted = true;
            orphan.DeletedAt = now;
            orphan.ModifiedAt = now;
        }

        var orphanMenus = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.WorkspaceId.HasValue
                && orphanIds.Contains(m.WorkspaceId.Value)
                && m.IsSystem
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        foreach (var menu in orphanMenus)
        {
            menu.IsActive = false;
            menu.IsDeleted = true;
            menu.DeletedAt = now;
            menu.ModifiedAt = now;
        }

        return orphans.Count;
    }
}
