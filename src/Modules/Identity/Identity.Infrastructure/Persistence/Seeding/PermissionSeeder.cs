using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Self-healing permission seeder — syncs permission definitions from all registered
/// <see cref="IModulePermissionProvider"/> instances:
///   • New permissions → inserted + active
///   • Existing permissions → metadata, category, feature gates, display order, and active state reconciled
///   • <c>RenamedFrom</c> definitions → renamed in place or role/tenant grants migrated + old retired
///   • Orphaned system permissions → logged, and soft-retired when <c>pruneOrphans</c> is enabled
/// </summary>
public static partial class PermissionSeeder
{
    /// <summary>
    /// Aggregates and synchronizes permission definitions from all registered module permission providers.
    /// </summary>
    public static Task<List<Permission>> SyncFromProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModulePermissionProvider> providers,
        ILogger logger,
        CancellationToken ct,
        bool pruneOrphans = false
    ) => SyncProvidersAsync(context, providers, logger, pruneOrphans, forRoleBootstrap: false, ct);

    /// <summary>
    /// Role reconciliation treats omitted permissions as revoked, even when orphan
    /// pruning is disabled. Check the complete account catalog before either write.
    /// </summary>
    public static Task<List<Permission>> SyncForRoleBootstrapAsync(
        IdentityDbContext context,
        IReadOnlyCollection<IModulePermissionProvider> providers,
        ILogger logger,
        CancellationToken ct,
        bool pruneOrphans = false
    ) =>
        SyncProvidersAsync(
            context,
            providers,
            logger,
            pruneOrphans && providers.Count > 0,
            forRoleBootstrap: true,
            ct
        );

    private static async Task<List<Permission>> SyncProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModulePermissionProvider> providers,
        ILogger logger,
        bool pruneOrphans,
        bool forRoleBootstrap,
        CancellationToken ct
    )
    {
        var definitions = providers
            .SelectMany(p =>
                p.GetPermissions()
                    .Select(
                        (d, idx) =>
                            (
                                Def: d with
                                {
                                    Category = d.Category ?? string.Empty,
                                    RequiredModule = d.RequiredModule ?? p.ModuleName,
                                    RequiredFeature = d.RequiredFeature
                                        ?? d.GetEffectiveRequiredFeatures().FirstOrDefault(),
                                },
                                Order: idx
                            )
                    )
            )
            .ToList();

        logger.LogDebug(
            "Permission sync: {Count} definitions collected from {Providers} providers",
            definitions.Count,
            providers.Count()
        );

        return await SyncDefinitionsAsync(
            context,
            definitions,
            logger,
            pruneOrphans,
            forRoleBootstrap,
            ct
        );
    }

    private static async Task<List<Permission>> SyncDefinitionsAsync(
        IdentityDbContext context,
        List<(PermissionDefinition Def, int Order)> definitions,
        ILogger logger,
        bool pruneOrphans,
        bool forRoleBootstrap,
        CancellationToken ct
    )
    {
        var existingPermissions = await context.Permissions.IgnoreQueryFilters().ToListAsync(ct);
        RequireAccountPermissionOwnership(
            definitions,
            existingPermissions,
            pruneOrphans || forRoleBootstrap
        );

        var existingByKey = new Dictionary<string, Permission>(StringComparer.OrdinalIgnoreCase);
        foreach (var perm in existingPermissions)
        {
            existingByKey.TryAdd($"{perm.Resource}.{perm.Action}", perm);
        }

        var counters = new PermissionSyncCounters();
        var activePermissions = new List<Permission>();
        var activeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        foreach (var (def, order) in definitions)
        {
            var key = $"{def.Resource}.{def.Action}";
            if (!activeKeys.Add(key))
            {
                continue;
            }

            // Declarative rename/conversion migration before insert
            if (
                !existingByKey.ContainsKey(key)
                && def.RenamedFrom is { Count: > 0 }
                && TryFindOldPermission(def.RenamedFrom, existingByKey, out var renameSource)
            )
            {
                var oldKey = $"{renameSource!.Resource}.{renameSource.Action}";
                existingByKey.Remove(oldKey);
                renameSource.Resource = def.Resource;
                renameSource.Action = def.Action;
                existingByKey[key] = renameSource;
                counters.Renamed++;
                logger.LogInformation(
                    "Permission sync: renamed system permission '{OldKey}' -> '{NewKey}' preserving role/tenant grants.",
                    oldKey,
                    key
                );
            }

            if (existingByKey.TryGetValue(key, out var existing))
            {
                if (ReconcileExistingPermission(existing, def, order, now))
                {
                    counters.Updated++;
                }

                if (def.RenamedFrom is { Count: > 0 })
                {
                    counters.Retired += await MergeAndRetireOldPermissionsAsync(
                        context,
                        def.RenamedFrom,
                        existing,
                        existingByKey,
                        now,
                        ct
                    );
                }

                activePermissions.Add(existing);
            }
            else
            {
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
                    DisplayOrder = order,
                    DefaultScope = "own_tenant",
                    IsSystem = true,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = now,
                };
                await context.Permissions.AddAsync(perm, ct);
                existingByKey[key] = perm;
                activePermissions.Add(perm);
                counters.Inserted++;
            }
        }

        var orphans = existingPermissions
            .Where(p =>
                p.IsSystem && !p.IsDeleted && !activeKeys.Contains($"{p.Resource}.{p.Action}")
            )
            .ToList();

        if (orphans.Count > 0)
        {
            if (pruneOrphans)
            {
                foreach (var orphan in orphans)
                {
                    orphan.IsActive = false;
                    orphan.IsDeleted = true;
                    orphan.DeletedAt = now;
                    orphan.ModifiedAt = now;
                    counters.Retired++;
                }
            }
            else
            {
                logger.LogWarning(
                    "Permission sync: {Count} orphaned system permission(s) absent from providers: {Keys}",
                    orphans.Count,
                    string.Join(", ", orphans.Select(o => $"{o.Resource}.{o.Action}").Take(25))
                );
            }
        }

        if (counters.HasChanges)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Permission sync complete: {Inserted} inserted, {Updated} updated, {Renamed} renamed, {Retired} retired, {Total} active",
                counters.Inserted,
                counters.Updated,
                counters.Renamed,
                counters.Retired,
                activePermissions.Count
            );
        }
        else
        {
            logger.LogDebug(
                "Permission sync: all {Total} permissions up-to-date",
                activePermissions.Count
            );
        }

        return activePermissions;
    }
}
