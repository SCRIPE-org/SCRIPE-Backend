using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;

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
        SyncCounter counter,
        CancellationToken ct
    )
    {
        foreach (var def in items)
        {
            Guid itemId;

            if (existingBySlug.TryGetValue(def.Slug.ToLowerInvariant(), out var existing))
            {
                // Only update system-managed items (preserve admin customizations)
                if (existing.IsSystem)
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
                    // Assign workspace if not already set (migration path)
                    if (workspaceId.HasValue && existing.WorkspaceId != workspaceId)
                    {
                        existing.WorkspaceId = workspaceId;
                        changed = true;
                    }
                    // Restore if soft-deleted
                    if (existing.IsDeleted)
                    {
                        existing.IsDeleted = false;
                        existing.DeletedAt = null;
                        changed = true;
                    }

                    if (changed)
                        counter.Updated++;
                }
                itemId = existing.Id;
            }
            else
            {
                // Insert new item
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
                    CreatedAt = DateTime.UtcNow,
                };
                await context.MenuItems.AddAsync(newItem, ct);
                existingBySlug[def.Slug.ToLowerInvariant()] = newItem;
                itemId = newItem.Id;
                counter.Inserted++;
            }

            // Recurse into children
            if (def.Children is { Count: > 0 })
            {
                await SyncItemsAsync(
                    context,
                    def.Children,
                    parentId: itemId,
                    workspaceId: workspaceId,
                    existingBySlug,
                    counter,
                    ct
                );
            }
        }
    }
}
