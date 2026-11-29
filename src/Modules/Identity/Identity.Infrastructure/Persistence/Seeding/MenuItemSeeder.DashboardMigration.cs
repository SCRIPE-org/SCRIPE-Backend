using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Legacy dashboard navigation migration and cleanup helpers for the admin workspace.
/// </summary>
public static partial class MenuItemSeeder
{
    /// <summary>
    /// Safely migrates legacy dashboard menu items in the "admin" workspace to "overview".
    /// Re-points RoleMenuItem permissions and TenantMenuOverrides with safe field semantics,
    /// then soft-deletes the legacy items.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous migration operation.</returns>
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
}
