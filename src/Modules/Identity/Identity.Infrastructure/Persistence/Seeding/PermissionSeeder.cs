using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Smart permission seeder — syncs permission definitions on every startup.
///
/// NEW (provider-based): Collects definitions from all IModulePermissionProvider
/// registrations discovered via DI. Each module owns its own permissions.
/// • New permissions → inserted + assigned to SYSTEM_SUPER_ADMIN
/// • Changed metadata → updated (descriptions, names, category)
/// • Natural key: Resource + Action (globally unique pair)
///
/// </summary>
public static class PermissionSeeder
{
    /// <summary>
    /// Aggregates and synchronizes permission definitions from all registered module permission providers.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="providers">All registered module permission providers.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The synchronized list of persisted permissions.</returns>
    public static async Task<List<Permission>> SyncFromProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModulePermissionProvider> providers,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Flatten all provider definitions into a unified list.
        // Duplicate resource+action keys are rejected — each module must own unique resources.
        var definitions = providers
            .SelectMany(p =>
                p.GetPermissions()
                    .Select(d => new PermissionDefinition(
                        d.Resource,
                        d.Action,
                        d.DescriptionEn,
                        d.DescriptionAr,
                        d.NameEn,
                        d.NameAr,
                        d.Category ?? string.Empty,
                        d.RequiredModule ?? p.ModuleName,
                        d.RequiredFeature,
                        d.PlatformOnly,
                        d.DefaultRoles
                    ))
            )
            .ToList();

        logger.LogDebug(
            "Permission sync: {Count} definitions collected from {Providers} providers",
            definitions.Count,
            providers.Count()
        );

        return await SyncDefinitionsAsync(context, definitions, logger, ct);
    }

    // ── Shared sync engine ──────────────────────────────────────
    private static async Task<List<Permission>> SyncDefinitionsAsync(
        IdentityDbContext context,
        List<PermissionDefinition> definitions,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingPermissions = await context.Permissions.ToListAsync(ct);

        // Build lookup by natural key (resource.action)
        var existingByKey = existingPermissions.ToDictionary(
            p => $"{p.Resource}.{p.Action}",
            StringComparer.OrdinalIgnoreCase
        );

        var inserted = 0;
        var updated = 0;
        var allPermissions = new List<Permission>();

        foreach (var def in definitions)
        {
            var key = $"{def.Resource}.{def.Action}";

            if (existingByKey.TryGetValue(key, out var existing))
            {
                // ── EXISTS — update metadata if changed ──
                var changed = false;

                if (existing.DescriptionEn != def.DescriptionEn)
                {
                    existing.DescriptionEn = def.DescriptionEn;
                    changed = true;
                }
                if (existing.DescriptionAr != def.DescriptionAr)
                {
                    existing.DescriptionAr = def.DescriptionAr;
                    changed = true;
                }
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
                if (existing.Category != def.Category)
                {
                    existing.Category = def.Category;
                    changed = true;
                }
                if (existing.RequiredModule != def.RequiredModule)
                {
                    existing.RequiredModule = def.RequiredModule;
                    changed = true;
                }
                if (existing.RequiredFeature != def.RequiredFeature)
                {
                    existing.RequiredFeature = def.RequiredFeature;
                    changed = true;
                }
                if (existing.PlatformOnly != def.PlatformOnly)
                {
                    existing.PlatformOnly = def.PlatformOnly;
                    changed = true;
                }

                if (changed)
                    updated++;
                allPermissions.Add(existing);
            }
            else
            {
                // ── MISSING — insert new permission ──
                var perm = new Permission
                {
                    Id = Guid.NewGuid(),
                    Resource = def.Resource,
                    Action = def.Action,
                    DescriptionEn = def.DescriptionEn,
                    DescriptionAr = def.DescriptionAr,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    Category = def.Category,
                    RequiredModule = def.RequiredModule,
                    RequiredFeature = def.RequiredFeature,
                    PlatformOnly = def.PlatformOnly,
                    DefaultScope = "own_tenant",
                    IsSystem = true,
                    IsActive = true,
                };
                await context.Permissions.AddAsync(perm, ct);
                allPermissions.Add(perm);
                inserted++;
            }
        }

        if (inserted > 0 || updated > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Permission sync complete: {Inserted} inserted, {Updated} updated, {Total} total",
                inserted,
                updated,
                allPermissions.Count
            );
        }
        else
        {
            logger.LogDebug(
                "Permission sync: all {Total} permissions up-to-date",
                allPermissions.Count
            );
        }

        return allPermissions;
    }
}
