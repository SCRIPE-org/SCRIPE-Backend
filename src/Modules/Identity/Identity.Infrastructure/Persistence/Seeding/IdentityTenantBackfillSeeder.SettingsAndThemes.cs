using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Legacy <c>RowVersion</c> backfill helpers for <see cref="IdentityTenantBackfillSeeder"/>.
/// </summary>
public static partial class IdentityTenantBackfillSeeder
{
    private static async Task BackfillMissingRowVersionsAndLegacyThemesAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var updatedSettingsCount = 0;
        var updatedTenantsCount = 0;

        while (true)
        {
            var legacySettings = await context
                .TenantSettings.IgnoreQueryFilters()
                .Where(s => s.RowVersion == null)
                .OrderBy(s => s.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (legacySettings.Count == 0)
            {
                break;
            }

            foreach (var setting in legacySettings)
            {
                setting.AdvanceRowVersion();
            }

            await context.SaveChangesAsync(ct);
            foreach (var setting in legacySettings)
            {
                context.Entry(setting).State = EntityState.Detached;
            }
            updatedSettingsCount += legacySettings.Count;
        }

        while (true)
        {
            var legacyTenants = await context
                .Tenants.IgnoreQueryFilters()
                .Where(t => t.RowVersion == null)
                .OrderBy(t => t.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (legacyTenants.Count == 0)
            {
                break;
            }

            foreach (var tenant in legacyTenants)
            {
                tenant.AdvanceRowVersion();
            }

            await context.SaveChangesAsync(ct);
            foreach (var tenant in legacyTenants)
            {
                context.Entry(tenant).State = EntityState.Detached;
            }
            updatedTenantsCount += legacyTenants.Count;
        }

        if (updatedSettingsCount > 0 || updatedTenantsCount > 0)
        {
            logger.LogInformation(
                "Backfilled Identity customization invariants ({Settings} TenantSettings RowVersions, {Tenants} Tenant RowVersions).",
                updatedSettingsCount,
                updatedTenantsCount
            );
        }
    }
}
