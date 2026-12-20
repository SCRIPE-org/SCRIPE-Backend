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
public static partial class MenuItemSeeder
{
    /// <summary>
    /// Synchronizes system menu items from all registered module menu providers.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="providers">All registered module menu providers.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <param name="pruneOrphans">When true, soft-retires orphaned system menu items absent from providers.</param>
    /// <returns>A task representing the asynchronous menu synchronization operation.</returns>
    public static async Task SyncFromProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModuleMenuProvider> providers,
        ILogger logger,
        CancellationToken ct,
        bool pruneOrphans = false
    )
    {
        // Build a workspace key → DB Id map for FK resolution
        var workspacesByKey = await context
            .Workspaces.AsNoTracking()
            .Where(w => !w.IsDeleted)
            .ToDictionaryAsync(w => w.Key.ToLowerInvariant(), w => w.Id, ct);

        // Build slug → existing MenuItem map (incl. soft-deleted for upsert safety)
        var existingMenuItems = await context.MenuItems.IgnoreQueryFilters().ToListAsync(ct);
        var existingBySlug = new Dictionary<string, MenuItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in existingMenuItems)
        {
            existingBySlug.TryAdd(item.Slug, item);
        }

        var counter = new SyncCounter();
        var activeSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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
                activeSlugs,
                counter,
                logger,
                ct
            );
        }

        counter.Retired += await ReconcileOrphanMenuItemsAsync(
            context,
            existingMenuItems,
            activeSlugs,
            pruneOrphans,
            logger,
            ct
        );

        if (
            counter.Inserted > 0
            || counter.Updated > 0
            || counter.Renamed > 0
            || counter.Retired > 0
        )
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Menu sync complete: {Inserted} inserted, {Updated} updated, {Renamed} renamed, {Retired} retired",
                counter.Inserted,
                counter.Updated,
                counter.Renamed,
                counter.Retired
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

        // Targeted migration: retire legacy my-subscription / my-plan items and migrate role landing targets
        await RetireLegacyMyAccountMenuItemsAsync(context, logger, ct);

        // Targeted migration: retire removed legacy customization items (menus, theme-management, theme-gallery)
        await RetireLegacyCustomizationMenuItemsAsync(context, logger, ct);

        // Targeted migration: retire deferred /media placeholder items while preserving backend media services
        await RetireLegacyMediaPlaceholderMenuItemsAsync(context, logger, ct);
    }

    /// <summary>
    /// Idempotently migrates any <see cref="Role.DefaultLandingTarget"/> pointing to a retired
    /// system menu slug (<c>menu:{oldSlug}</c>) to <paramref name="replacementTarget"/>.
    /// </summary>
    internal static async Task MigrateRetiredLandingTargetsAsync(
        IdentityDbContext context,
        string oldSlug,
        string? replacementTarget,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(oldSlug))
            return;

        var oldTarget = $"menu:{oldSlug.Trim().ToLowerInvariant()}";
        var normalizedReplacement = string.IsNullOrWhiteSpace(replacementTarget)
            ? null
            : replacementTarget.Trim().ToLowerInvariant();
        var canRetainEnforcement =
            normalizedReplacement is not null
            && normalizedReplacement != "default"
            && normalizedReplacement != "hub";

        var affectedRoles = await context
            .Roles.IgnoreQueryFilters()
            .Where(r =>
                !r.IsDeleted
                && r.DefaultLandingTarget != null
                && r.DefaultLandingTarget.ToLower() == oldTarget
            )
            .ToListAsync(ct);

        if (affectedRoles.Count == 0)
            return;

        var now = DateTime.UtcNow;
        foreach (var role in affectedRoles)
        {
            role.DefaultLandingTarget = normalizedReplacement;
            if (!canRetainEnforcement)
            {
                role.IsLandingEnforced = false;
            }
            role.ModifiedAt = now;
            role.AdvanceRowVersion();
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Migrated {Count} role landing target(s) from retired slug '{OldTarget}' to '{ReplacementTarget}'.",
            affectedRoles.Count,
            oldTarget,
            normalizedReplacement ?? "<default>"
        );
    }

    // ── Counter class (ref ints not allowed in async methods in C#) ──
    private sealed class SyncCounter
    {
        public int Inserted;
        public int Updated;
        public int Renamed;
        public int Retired;
    }
}
