using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provider tree synchronization, slug rename migration, and orphan reconciliation helpers for <see cref="MenuItemSeeder"/>.
/// </summary>
public static partial class MenuItemSeeder
{
    private static bool TryFindOldMenuItem(
        IReadOnlyList<string> oldSlugs,
        Dictionary<string, MenuItem> existingBySlug,
        out MenuItem? match
    )
    {
        foreach (var oldSlug in oldSlugs)
        {
            if (existingBySlug.TryGetValue(oldSlug, out match) && match.IsSystem)
            {
                return true;
            }
        }

        match = null;
        return false;
    }

    private static bool ReconcileExistingMenuItem(
        MenuItem existing,
        MenuItemDefinition def,
        Guid? parentId,
        Guid? workspaceId,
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
        if (existing.Order != def.SortOrder)
        {
            existing.Order = def.SortOrder;
            changed = true;
        }
        if (existing.Href != def.Route)
        {
            existing.Href = def.Route;
            changed = true;
        }
        if (existing.Resource != def.Resource)
        {
            existing.Resource = def.Resource;
            changed = true;
        }
        if (existing.FeatureFlag != def.FeatureFlag)
        {
            existing.FeatureFlag = def.FeatureFlag;
            changed = true;
        }
        if (existing.RequiresTenantContext != def.RequiresTenantContext)
        {
            existing.RequiresTenantContext = def.RequiresTenantContext;
            changed = true;
        }
        if (existing.RequiresPlatformContext != def.RequiresPlatformContext)
        {
            existing.RequiresPlatformContext = def.RequiresPlatformContext;
            changed = true;
        }
        if (existing.ParentMenuItemId != parentId)
        {
            existing.ParentMenuItemId = parentId;
            changed = true;
        }
        if (workspaceId.HasValue && existing.WorkspaceId != workspaceId)
        {
            existing.WorkspaceId = workspaceId;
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

    private static async Task<int> MergeAndRetireOldMenuItemsAsync(
        IdentityDbContext context,
        IReadOnlyList<string> oldSlugs,
        MenuItem target,
        Dictionary<string, MenuItem> existingBySlug,
        DateTime now,
        ILogger logger,
        CancellationToken ct
    )
    {
        var retired = 0;
        foreach (var oldSlug in oldSlugs)
        {
            if (
                string.Equals(oldSlug, target.Slug, StringComparison.OrdinalIgnoreCase)
                || !existingBySlug.TryGetValue(oldSlug, out var oldItem)
                || !oldItem.IsSystem
                || oldItem.Id == target.Id
            )
            {
                continue;
            }

            var targetRoleIds = await context
                .RoleMenuItems.IgnoreQueryFilters()
                .Where(rm => rm.MenuItemId == target.Id && !rm.IsDeleted)
                .Select(rm => rm.RoleId)
                .ToHashSetAsync(ct);

            var oldGrants = await context
                .RoleMenuItems.IgnoreQueryFilters()
                .Where(rm => rm.MenuItemId == oldItem.Id && !rm.IsDeleted)
                .ToListAsync(ct);

            foreach (var grant in oldGrants)
            {
                if (!targetRoleIds.Contains(grant.RoleId))
                {
                    await context.RoleMenuItems.AddAsync(
                        new RoleMenuItem
                        {
                            Id = Guid.NewGuid(),
                            RoleId = grant.RoleId,
                            MenuItemId = target.Id,
                            CreatedAt = now,
                        },
                        ct
                    );
                    targetRoleIds.Add(grant.RoleId);
                }
            }

            await MigrateRetiredLandingTargetsAsync(
                context,
                oldSlug,
                $"menu:{target.Slug}",
                logger,
                ct
            );

            if (!oldItem.IsDeleted || oldItem.IsActive)
            {
                oldItem.IsActive = false;
                oldItem.IsDeleted = true;
                oldItem.DeletedAt = now;
                oldItem.ModifiedAt = now;
                retired++;
            }
        }

        return retired;
    }

    private static async Task<int> ReconcileOrphanMenuItemsAsync(
        IdentityDbContext context,
        List<MenuItem> existingMenuItems,
        HashSet<string> activeSlugs,
        bool pruneOrphans,
        ILogger logger,
        CancellationToken ct
    )
    {
        var orphans = existingMenuItems
            .Where(m => m.IsSystem && !m.IsDeleted && !activeSlugs.Contains(m.Slug))
            .ToList();

        if (orphans.Count == 0)
        {
            return 0;
        }

        if (!pruneOrphans)
        {
            logger.LogWarning(
                "Menu sync: {Count} orphaned system menu item(s) absent from providers: {Slugs}",
                orphans.Count,
                string.Join(", ", orphans.Select(o => o.Slug).Take(25))
            );
            return 0;
        }

        var now = DateTime.UtcNow;
        var orphanById = orphans.ToDictionary(m => m.Id);
        var orphanIds = orphanById.Keys.ToList();

        var survivingChildren = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                !m.IsDeleted
                && m.ParentMenuItemId.HasValue
                && orphanIds.Contains(m.ParentMenuItemId.Value)
                && !orphanIds.Contains(m.Id)
            )
            .ToListAsync(ct);

        foreach (var child in survivingChildren)
        {
            child.ParentMenuItemId = ResolveSurvivingParentAndInheritConstraints(child, orphanById);
            child.ModifiedAt = now;
        }

        var orphanSlugs = orphans.Select(o => o.Slug.ToLowerInvariant()).Distinct().ToArray();
        var liveCustomSlugs = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                !m.IsSystem && !m.IsDeleted && m.IsActive && orphanSlugs.Contains(m.Slug.ToLower())
            )
            .Select(m => m.Slug)
            .ToListAsync(ct);
        var liveCustomSlugSet = new HashSet<string>(
            liveCustomSlugs,
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var orphan in orphans)
        {
            orphan.IsActive = false;
            orphan.IsDeleted = true;
            orphan.DeletedAt = now;
            orphan.ModifiedAt = now;
            if (!liveCustomSlugSet.Contains(orphan.Slug))
            {
                await MigrateRetiredLandingTargetsAsync(context, orphan.Slug, null, logger, ct);
            }
        }

        return orphans.Count;
    }
}
