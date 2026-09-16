using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Menu item seeder.
///
/// NEW (provider-based): SyncFromProvidersAsync collects all IModuleMenuProvider
/// registrations and smart-syncs (upsert by Slug) menu items into the database.
/// WorkspaceId is resolved via the Workspace.Key foreign key.
///
/// Strategy:
///   • Slug is the natural sync key — stable, globally unique, never change once deployed.
///   • New slugs → INSERT (IsSystem = true)
///   • Existing system items (IsSystem = true) → UPDATE metadata only (name, icon, order, href,
///     resource, feature flag, context requirements, parent, workspace)
///   • Custom items (IsSystem = false) → NEVER modified by this seeder
///   • Hierarchy: Children are inserted with ParentMenuItemId set to the parent's DB Id.
///   • WorkspaceId: resolved from Workspace.Key after WorkspaceSeeder has run.
///
/// LEGACY FALLBACK: SeedIfEmptyAsync is kept for backward-compatibility.
/// It seeds the old flat structure only when the table is completely empty.
/// </summary>
public static class MenuItemSeeder
{
    /// <summary>
    /// NEW: Provider-aware smart-sync. Run AFTER WorkspaceSeeder so Workspaces exist.
    /// </summary>
    public static async Task SyncFromProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModuleMenuProvider> providers,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Build a workspace key → DB Id map for FK resolution
        var workspacesByKey = await context.Workspaces
            .AsNoTracking()
            .Where(w => !w.IsDeleted)
            .ToDictionaryAsync(w => w.Key.ToLowerInvariant(), w => w.Id, ct);

        // Build slug → existing MenuItem map (incl. soft-deleted for upsert safety)
        var existingBySlug = await context.MenuItems
            .IgnoreQueryFilters()
            .ToDictionaryAsync(m => m.Slug.ToLowerInvariant(), ct);

        var counter = new SyncCounter();

        foreach (var provider in providers)
        {
            // Resolve the workspace for this provider
            workspacesByKey.TryGetValue(
                provider.Workspace.Key.ToLowerInvariant(),
                out var workspaceId
            );

            // Flatten the tree (DFS) and sync each item
            await SyncItemsAsync(
                context,
                provider.GetMenuItems(),
                parentId: null,
                workspaceId: workspaceId == Guid.Empty ? null : workspaceId,
                existingBySlug,
                counter,
                ct
            );
        }

        if (counter.Inserted > 0 || counter.Updated > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Menu sync complete: {Inserted} inserted, {Updated} updated",
                counter.Inserted,
                counter.Updated
            );
        }
        else
        {
            logger.LogDebug("Menu sync: all items up-to-date");
        }
    }

    // ── Counter class (ref ints not allowed in async methods in C#) ──
    private sealed class SyncCounter
    {
        public int Inserted;
        public int Updated;
    }

    // ── Recursive tree sync ─────────────────────────────────────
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

                    if (existing.NameEn != def.NameEn) { existing.NameEn = def.NameEn; changed = true; }
                    if (existing.NameAr != def.NameAr) { existing.NameAr = def.NameAr; changed = true; }
                    if (existing.Icon != def.Icon) { existing.Icon = def.Icon; changed = true; }
                    if (existing.Order != def.SortOrder) { existing.Order = def.SortOrder; changed = true; }
                    if (existing.Href != def.Route) { existing.Href = def.Route; changed = true; }
                    if (existing.Resource != def.Resource) { existing.Resource = def.Resource; changed = true; }
                    if (existing.FeatureFlag != def.FeatureFlag) { existing.FeatureFlag = def.FeatureFlag; changed = true; }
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
                    context, def.Children,
                    parentId: itemId,
                    workspaceId: workspaceId,
                    existingBySlug,
                    counter, ct
                );
            }
        }
    }
}
