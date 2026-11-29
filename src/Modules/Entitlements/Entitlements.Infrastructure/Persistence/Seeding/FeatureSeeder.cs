using Core.Application.Abstractions.Seeding;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Feature catalog on application startup using DI-discovered
/// <see cref="IModuleFeatureProvider"/> implementations.
///
/// Architecture:
///   - Provider-first, provider-only: no legacy static fallback list.
///   - Each module owns its feature definitions via <see cref="IModuleFeatureProvider"/>.
///   - Engine is idempotent — existing features are never mutated (safe to re-run).
///   - If two providers declare the same key, the last-registered provider wins.
/// </summary>
public static class FeatureSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var logger = scope
            .ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("FeatureSeeder");

        // ── 1. Collect features from all registered IModuleFeatureProvider instances ──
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
            .Select(g => g.Last()) // last provider wins on duplicate keys
            .OrderBy(f => f.SortOrder)
            .ToList();

        logger.LogDebug(
            "FeatureSeeder: {ProviderCount} provider(s) supplied {FeatureCount} unique feature definition(s)",
            providers.Count,
            featureDefs.Count
        );

        // ── 2. Upsert (insert-only) each feature ──
        var created = 0;

        foreach (var def in featureDefs)
        {
            var isInternal =
                def.Key == "Identity.AdminPoolMode"
                || def.Key == "Identity.TotalAdminPool"
                || def.Key == "Identity.TotalTenantPool"
                || def.Key.StartsWith("Entitlements.", StringComparison.OrdinalIgnoreCase);
            var existing = await repo.GetByNameAsync(def.Key);
            if (existing != null)
            {
                if (isInternal && existing.IsVisibleInUI)
                {
                    existing.IsVisibleInUI = false;
                    repo.Update(existing);
                    created++;
                }
                continue;
            }

            await repo.AddAsync(
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = def.Key,
                    DisplayNameEn = def.NameEn,
                    DisplayNameAr = def.NameAr,
                    Description = def.DescriptionEn,
                    ValueType = ParseValueType(def.ValueType),
                    DefaultValue = def.DefaultValue,
                    Module = DeriveModule(def.Key),
                    Category = def.Category,
                    SortOrder = def.SortOrder,
                    IsVisibleInUI = !isInternal,
                    IsSystem = true,
                    IsActive = true,
                    IsMarketingOnly = def.IsMarketingOnly,
                }
            );

            created++;
        }

        // ── 3. Persist & log ──
        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation(
                "FeatureSeeder: Created {Created} new feature(s) out of {Total} defined",
                created,
                featureDefs.Count
            );
        }
        else
        {
            logger.LogDebug(
                "FeatureSeeder: All {Total} feature(s) already exist — nothing to do",
                featureDefs.Count
            );
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static FeatureValueType ParseValueType(string valueType) =>
        valueType?.Trim().ToLowerInvariant() switch
        {
            "numeric" => FeatureValueType.Numeric,
            "string" => FeatureValueType.Text,
            _ => FeatureValueType.Boolean, // default / "boolean"
        };

    /// <summary>
    /// Derives the Module segment from the feature key's first dot-separated part.
    /// e.g. "Identity.Admins.Enabled" → "Identity"
    /// </summary>
    private static string DeriveModule(string key)
    {
        var dot = key.IndexOf('.');
        return dot > 0 ? key[..dot] : key;
    }
}
