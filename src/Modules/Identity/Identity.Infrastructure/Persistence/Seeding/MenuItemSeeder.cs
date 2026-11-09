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
        var workspacesByKey = await context
            .Workspaces.AsNoTracking()
            .Where(w => !w.IsDeleted)
            .ToDictionaryAsync(w => w.Key.ToLowerInvariant(), w => w.Id, ct);

        // Build slug → existing MenuItem map (incl. soft-deleted for upsert safety)
        var existingBySlug = await context
            .MenuItems.IgnoreQueryFilters()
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

        // Targeted migration: safely retire legacy "dashboard" in admin workspace
        await MigrateLegacyDashboardMenuItemAsync(context, logger, ct);

        // Targeted migration: safely retire legacy raw join-table items in party-kernel workspace
        await RetireLegacyPartyKernelMenuItemsAsync(context, logger, ct);

        // Targeted migration: safely retire legacy venue menu items in venue workspace (Phase 2)
        await RetireLegacyVenueMenuItemsAsync(context, logger, ct);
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

    /// <summary>
    /// Safely migrates legacy dashboard menu items in the "admin" workspace to "overview".
    /// Re-points RoleMenuItem permissions and TenantMenuOverrides with safe field semantics,
    /// then soft-deletes the legacy items.
    /// </summary>
    public static async Task MigrateLegacyDashboardMenuItemAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var adminWorkspace = await context
            .Workspaces.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key.ToLower() == "admin", ct);

        if (adminWorkspace == null)
            return;

        var overviewItem = await context
            .MenuItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m => m.WorkspaceId == adminWorkspace.Id && m.Slug.ToLower() == "overview",
                ct
            );

        if (overviewItem == null)
            return;

        // Legacy items to migrate: "dashboard" and "home"
        var legacySlugs = new[] { "dashboard", "home" };
        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.WorkspaceId == adminWorkspace.Id
                && legacySlugs.Contains(m.Slug.ToLower())
                && m.Id != overviewItem.Id
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        if (legacyItems.Count == 0)
            return;

        foreach (var legacyItem in legacyItems)
        {
            // 1. Migrate RoleMenuItem associations (prevent role lockout)
            var roleMappings = await context
                .RoleMenuItems.IgnoreQueryFilters()
                .Where(rm => rm.MenuItemId == legacyItem.Id)
                .ToListAsync(ct);

            foreach (var rm in roleMappings)
            {
                var exists = await context
                    .RoleMenuItems.IgnoreQueryFilters()
                    .AnyAsync(x => x.RoleId == rm.RoleId && x.MenuItemId == overviewItem.Id, ct);

                if (!exists)
                {
                    rm.MenuItemId = overviewItem.Id;
                }
                else
                {
                    context.RoleMenuItems.Remove(rm);
                }
            }

            // 2. Migrate TenantMenuOverrides with Field-by-Field Semantics
            var tenantOverrides = await context
                .TenantMenuOverrides.IgnoreQueryFilters()
                .Where(tmo => tmo.MenuItemId == legacyItem.Id)
                .ToListAsync(ct);

            foreach (var tmo in tenantOverrides)
            {
                var existingOverviewOverride = await context
                    .TenantMenuOverrides.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.TenantId == tmo.TenantId
                            && x.AdminId == tmo.AdminId
                            && x.Scope == tmo.Scope
                            && x.MenuItemId == overviewItem.Id,
                        ct
                    );

                if (existingOverviewOverride == null)
                {
                    tmo.MenuItemId = overviewItem.Id;

                    // Clean up default names so new localized "Overview" appears
                    if (
                        tmo.NameEnOverride?.Trim()
                            .Equals("Dashboard", StringComparison.OrdinalIgnoreCase) == true
                        || tmo.NameEnOverride?.Trim()
                            .Equals("System Dashboard", StringComparison.OrdinalIgnoreCase) == true
                    )
                    {
                        tmo.NameEnOverride = null;
                        tmo.NameArOverride = null;
                    }

                    // Reset IsHidden to false (Overview is mandatory landing)
                    tmo.IsHidden = false;
                }
                else
                {
                    context.TenantMenuOverrides.Remove(tmo);
                }
            }

            // 3. Soft-delete legacy item
            legacyItem.IsActive = false;
            legacyItem.IsDeleted = true;
            legacyItem.DeletedAt = DateTime.UtcNow;
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Legacy dashboard menu migration complete in admin workspace.");
    }

    /// <summary>
    /// Safely retires the 6 raw join-table CRUD menu items in the "party-kernel" workspace
    /// and ensures roles with access to "parties" also receive access to "contacts-overview".
    /// </summary>
    public static async Task RetireLegacyPartyKernelMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var partyWorkspace = await context
            .Workspaces.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key.ToLower() == "party-kernel", ct);

        if (partyWorkspace == null)
            return;

        var overviewItem = await context
            .MenuItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m =>
                    m.WorkspaceId == partyWorkspace.Id
                    && m.Slug.ToLower() == "contacts-overview"
                    && !m.IsDeleted,
                ct
            );

        var directoryItem = await context
            .MenuItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m =>
                    m.WorkspaceId == partyWorkspace.Id
                    && m.Slug.ToLower() == "parties"
                    && !m.IsDeleted,
                ct
            );

        var retiredSlugs = new[]
        {
            "party-people",
            "party-organizations",
            "party-roles",
            "party-relationships",
            "contact-points",
            "merge-candidates",
        };

        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.WorkspaceId == partyWorkspace.Id
                && m.IsSystem
                && retiredSlugs.Contains(m.Slug.ToLower())
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        var changed = false;

        foreach (var legacyItem in legacyItems)
        {
            legacyItem.IsActive = false;
            legacyItem.IsDeleted = true;
            legacyItem.DeletedAt = DateTime.UtcNow;
            changed = true;
        }

        if (overviewItem != null && directoryItem != null)
        {
            var directoryRoles = await context
                .RoleMenuItems.IgnoreQueryFilters()
                .Where(rm => rm.MenuItemId == directoryItem.Id && !rm.IsDeleted)
                .Select(rm => rm.RoleId)
                .Distinct()
                .ToListAsync(ct);

            foreach (var roleId in directoryRoles)
            {
                var hasOverview = await context
                    .RoleMenuItems.IgnoreQueryFilters()
                    .AnyAsync(
                        rm =>
                            rm.RoleId == roleId
                            && rm.MenuItemId == overviewItem.Id
                            && !rm.IsDeleted,
                        ct
                    );

                if (!hasOverview)
                {
                    await context.RoleMenuItems.AddAsync(
                        new RoleMenuItem
                        {
                            Id = Guid.NewGuid(),
                            RoleId = roleId,
                            MenuItemId = overviewItem.Id,
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                    changed = true;
                }
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "PartyKernel menu reconciliation complete: retired {Count} raw join-table items.",
                legacyItems.Count
            );
        }
    }

    /// <summary>
    /// Safely retires the 5 legacy Venue menu items in the "venue" workspace
    /// that were consolidated in Phase 2:
    /// venue-resource-builder, venue-resource-profiles, venue-sites, venue-setup, venue-availability.
    /// </summary>
    public static async Task RetireLegacyVenueMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        var legacySlugs = new[]
        {
            "venue-resource-builder",
            "venue-resource-profiles",
            "venue-sites",
            "venue-setup",
            "venue-availability",
        };

        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                (legacySlugs.Contains(m.Slug) || legacySlugs.Contains(m.Slug.ToLower()))
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        if (legacyItems.Count > 0)
        {
            foreach (var item in legacyItems)
            {
                item.IsDeleted = true;
                item.IsActive = false;
                item.DeletedAt = DateTime.UtcNow;
                item.ModifiedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Venue menu reconciliation complete: retired {Count} legacy menu items.",
                legacyItems.Count
            );
        }
    }

    /// <summary>
    /// Overload for callers specifying only context and optional cancellationToken.
    /// </summary>
    public static Task RetireLegacyVenueMenuItemsAsync(
        IdentityDbContext context,
        CancellationToken cancellationToken = default
    ) =>
        RetireLegacyVenueMenuItemsAsync(
            context,
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
            cancellationToken
        );
}
