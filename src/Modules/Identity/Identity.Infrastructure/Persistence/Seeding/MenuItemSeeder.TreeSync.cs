using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Recursive provider-to-database menu hierarchy synchronization helpers.
/// </summary>
public static partial class MenuItemSeeder
{
    private static async Task SyncItemsAsync(
        IdentityDbContext context,
        IReadOnlyList<MenuItemDefinition> items,
        Guid? parentId,
        Guid? workspaceId,
        Dictionary<string, MenuItem> existingBySlug,
        HashSet<string> activeSlugs,
        SyncCounter counter,
        ILogger logger,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        foreach (var def in items)
        {
            activeSlugs.Add(def.Slug);
            Guid itemId;

            if (
                !existingBySlug.ContainsKey(def.Slug)
                && def.RenamedFrom is { Count: > 0 }
                && TryFindOldMenuItem(def.RenamedFrom, existingBySlug, out var renameSource)
            )
            {
                var oldSlug = renameSource!.Slug;
                existingBySlug.Remove(oldSlug);
                renameSource.Slug = def.Slug;
                renameSource.ModifiedAt = now;
                existingBySlug[def.Slug] = renameSource;
                counter.Renamed++;
                await MigrateRetiredLandingTargetsAsync(
                    context,
                    oldSlug,
                    $"menu:{def.Slug}",
                    logger,
                    ct
                );
            }

            if (existingBySlug.TryGetValue(def.Slug, out var existing))
            {
                if (
                    existing.IsSystem
                    && ReconcileExistingMenuItem(existing, def, parentId, workspaceId, now)
                )
                {
                    counter.Updated++;
                }

                if (def.RenamedFrom is { Count: > 0 })
                {
                    counter.Retired += await MergeAndRetireOldMenuItemsAsync(
                        context,
                        def.RenamedFrom,
                        existing,
                        existingBySlug,
                        now,
                        logger,
                        ct
                    );
                }

                itemId = existing.Id;
            }
            else
            {
                var newItem = new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = def.Slug,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    Icon = def.Icon,
                    Href = def.Route,
                    Order = def.SortOrder,
                    Resource = def.Resource,
                    FeatureFlag = def.FeatureFlag,
                    ParentMenuItemId = parentId,
                    WorkspaceId = workspaceId,
                    RequiresTenantContext = def.RequiresTenantContext,
                    RequiresPlatformContext = def.RequiresPlatformContext,
                    IsActive = true,
                    IsSystem = true,
                    IsDeleted = false,
                    CreatedAt = now,
                };
                await context.MenuItems.AddAsync(newItem, ct);
                existingBySlug[def.Slug] = newItem;
                itemId = newItem.Id;
                counter.Inserted++;
            }

            if (def.Children is { Count: > 0 })
            {
                await SyncItemsAsync(
                    context,
                    def.Children,
                    parentId: itemId,
                    workspaceId: workspaceId,
                    existingBySlug,
                    activeSlugs,
                    counter,
                    logger,
                    ct
                );
            }
        }
    }
}
