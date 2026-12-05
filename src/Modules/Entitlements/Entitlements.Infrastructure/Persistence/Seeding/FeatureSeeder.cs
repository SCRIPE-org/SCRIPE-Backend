using Core.Application.Abstractions.Seeding;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Self-healing Feature catalog seeder powered by DI-discovered
/// <see cref="IModuleFeatureProvider"/> implementations.
///
/// Architecture:
///   - Provider-first, provider-only: each module owns its feature definitions.
///   - Reconciles new features, metadata updates, soft-delete restorations, and <c>RenamedFrom</c> migrations.
///   - Detects orphaned system features and soft-retires them when <c>pruneOrphans</c> is enabled.
/// </summary>
public static partial class FeatureSeeder
{
    /// <summary>Seeds and reconciles features without pruning orphaned system features.</summary>
    public static Task SeedAsync(IServiceProvider serviceProvider) =>
        SeedAsync(serviceProvider, pruneOrphans: false, CancellationToken.None);

    /// <summary>Seeds and reconciles features from all registered <see cref="IModuleFeatureProvider"/> instances.</summary>
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        bool pruneOrphans,
        CancellationToken ct = default
    )
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var logger = scope
            .ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("FeatureSeeder");

        var providers = scope.ServiceProvider.GetServices<IModuleFeatureProvider>().ToList();
        if (providers.Count == 0)
        {
            logger.LogWarning(
                "FeatureSeeder: No IModuleFeatureProvider registrations found — seeding skipped."
            );
            return;
        }

        var featureDefs = providers
            .SelectMany(p => p.GetFeatures())
            .GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .OrderBy(f => f.SortOrder)
            .ToList();

        var existingFeatures = await db.Features.IgnoreQueryFilters().ToListAsync(ct);
        var byName = new Dictionary<string, Feature>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in existingFeatures)
        {
            byName.TryAdd(existing.Name, existing);
        }

        var counters = new FeatureSyncCounters();
        var now = DateTime.UtcNow;

        foreach (var def in featureDefs)
        {
            var isInternal = IsInternalUiHidden(def.Key);

            // Handle declarative renames / conversions before insert
            if (
                !byName.ContainsKey(def.Key)
                && def.RenamedFrom is { Count: > 0 }
                && TryFindOldFeature(def.RenamedFrom, byName, out var renameSource)
            )
            {
                byName.Remove(renameSource!.Name);
                renameSource.Name = def.Key;
                byName[def.Key] = renameSource;
                counters.Renamed++;
                logger.LogInformation(
                    "FeatureSeeder: Renamed system feature '{OldKey}' -> '{NewKey}' preserving foreign keys.",
                    renameSource.Name,
                    def.Key
                );
            }

            if (byName.TryGetValue(def.Key, out var existing))
            {
                if (ReconcileExistingFeature(existing, def, isInternal, now))
                {
                    counters.Updated++;
                }

                if (def.RenamedFrom is { Count: > 0 })
                {
                    counters.Retired += await MergeAndRetireOldFeaturesAsync(
                        db,
                        def.RenamedFrom,
                        existing,
                        byName,
                        now,
                        ct
                    );
                }
            }
            else
            {
                var created = CreateFeature(def, isInternal, now);
                await db.Features.AddAsync(created, ct);
                byName[created.Name] = created;
                counters.Created++;
            }
        }

        var activeKeys = featureDefs.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphans = existingFeatures
            .Where(f => f.IsSystem && !f.IsDeleted && !activeKeys.Contains(f.Name))
            .ToList();

        if (orphans.Count > 0)
        {
            if (pruneOrphans)
            {
                counters.Retired += await RetireOrphanFeaturesAsync(db, orphans, now, ct);
            }
            else
            {
                logger.LogWarning(
                    "FeatureSeeder: {Count} orphaned system feature(s) in DB are not declared by any provider: {Keys}",
                    orphans.Count,
                    string.Join(", ", orphans.Select(o => o.Name).Take(25))
                );
            }
        }

        if (counters.HasChanges)
        {
            await unitOfWork.SaveChangesAsync(ct);
            logger.LogInformation(
                "FeatureSeeder: {Created} created, {Updated} updated, {Renamed} renamed, {Retired} retired ({Total} defined).",
                counters.Created,
                counters.Updated,
                counters.Renamed,
                counters.Retired,
                featureDefs.Count
            );
        }
        else
        {
            logger.LogDebug(
                "FeatureSeeder: All {Total} feature(s) up-to-date.",
                featureDefs.Count
            );
        }
    }
}
