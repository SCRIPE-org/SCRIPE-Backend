using Core.Application.Abstractions.Seeding;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Seeding;

public static partial class FeatureSeeder
{
    private sealed class FeatureSyncCounters
    {
        public int Created;
        public int Updated;
        public int Renamed;
        public int Retired;
        public bool HasChanges => Created > 0 || Updated > 0 || Renamed > 0 || Retired > 0;
    }

    private static bool IsInternalUiHidden(string key) =>
        key == "Identity.AdminPoolMode"
        || key == "Identity.TotalAdminPool"
        || key == "Identity.TotalTenantPool"
        || key.StartsWith("Entitlements.", StringComparison.OrdinalIgnoreCase);

    private static bool TryFindOldFeature(
        IReadOnlyList<string> oldKeys,
        Dictionary<string, Feature> byName,
        out Feature? match
    )
    {
        foreach (var oldKey in oldKeys)
        {
            if (byName.TryGetValue(oldKey, out match) && match.IsSystem)
            {
                return true;
            }
        }

        match = null;
        return false;
    }

    private static bool ReconcileExistingFeature(
        Feature existing,
        FeatureDefinition def,
        bool isInternal,
        DateTime now
    )
    {
        var changed = false;
        var targetType = ParseValueType(def.ValueType);
        var targetModule = DeriveModule(def.Key);
        var targetVisible = !isInternal;

        if (!existing.IsSystem)
        {
            existing.IsSystem = true;
            changed = true;
        }
        if (existing.DisplayNameEn != def.NameEn)
        {
            existing.DisplayNameEn = def.NameEn;
            changed = true;
        }
        if (existing.DisplayNameAr != def.NameAr)
        {
            existing.DisplayNameAr = def.NameAr;
            changed = true;
        }
        if (existing.Description != def.DescriptionEn)
        {
            existing.Description = def.DescriptionEn;
            changed = true;
        }
        if (existing.ValueType != targetType)
        {
            existing.ValueType = targetType;
            changed = true;
        }
        if (existing.DefaultValue != def.DefaultValue)
        {
            existing.DefaultValue = def.DefaultValue;
            changed = true;
        }
        if (existing.Module != targetModule)
        {
            existing.Module = targetModule;
            changed = true;
        }
        if (existing.Category != def.Category)
        {
            existing.Category = def.Category;
            changed = true;
        }
        if (existing.SortOrder != def.SortOrder)
        {
            existing.SortOrder = def.SortOrder;
            changed = true;
        }
        if (existing.IsVisibleInUI != targetVisible)
        {
            existing.IsVisibleInUI = targetVisible;
            changed = true;
        }
        if (existing.IsMarketingOnly != def.IsMarketingOnly)
        {
            existing.IsMarketingOnly = def.IsMarketingOnly;
            changed = true;
        }
        if (!existing.IsActive)
        {
            existing.IsActive = true;
            changed = true;
        }
        if (existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            changed = true;
        }
        if (changed)
        {
            existing.ModifiedAt = now;
        }

        return changed;
    }

    private static Feature CreateFeature(FeatureDefinition def, bool isInternal, DateTime now) =>
        new()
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
            IsDeleted = false,
            IsMarketingOnly = def.IsMarketingOnly,
            CreatedAt = now,
        };

    private static async Task<int> MergeAndRetireOldFeaturesAsync(
        EntitlementsDbContext db,
        IReadOnlyList<string> oldKeys,
        Feature target,
        Dictionary<string, Feature> byName,
        DateTime now,
        CancellationToken ct
    )
    {
        var retired = 0;
        foreach (var oldKey in oldKeys)
        {
            if (
                string.Equals(oldKey, target.Name, StringComparison.OrdinalIgnoreCase)
                || !byName.TryGetValue(oldKey, out var oldFeature)
                || !oldFeature.IsSystem
                || oldFeature.Id == target.Id
            )
            {
                continue;
            }

            // Migrate custom tenant overrides from old FeatureId to new FeatureId
            var oldOverrides = await db
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .Where(o => o.FeatureId == oldFeature.Id && !o.IsDeleted)
                .ToListAsync(ct);

            var existingTargetOverrideTenants = await db
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .Where(o => o.FeatureId == target.Id && !o.IsDeleted)
                .Select(o => o.TenantId)
                .ToHashSetAsync(ct);

            foreach (var ov in oldOverrides)
            {
                if (!existingTargetOverrideTenants.Contains(ov.TenantId))
                {
                    ov.FeatureId = target.Id;
                    ov.ModifiedAt = now;
                }
                else
                {
                    ov.IsActive = false;
                    ov.IsDeleted = true;
                    ov.DeletedAt = now;
                }
            }

            if (!oldFeature.IsDeleted || oldFeature.IsActive)
            {
                oldFeature.IsActive = false;
                oldFeature.IsDeleted = true;
                oldFeature.DeletedAt = now;
                oldFeature.ModifiedAt = now;
                retired++;
            }
        }

        return retired;
    }

    private static async Task<int> RetireOrphanFeaturesAsync(
        EntitlementsDbContext db,
        List<Feature> orphans,
        DateTime now,
        CancellationToken ct
    )
    {
        var orphanIds = orphans.Select(o => o.Id).ToHashSet();
        foreach (var orphan in orphans)
        {
            orphan.IsActive = false;
            orphan.IsDeleted = true;
            orphan.DeletedAt = now;
            orphan.ModifiedAt = now;
        }

        // Soft-retire orphaned EditionFeatures on system editions only
        var systemEditionIds = await db
            .Editions.AsNoTracking()
            .Where(e => e.IsSystem && !e.IsDeleted)
            .Select(e => e.Id)
            .ToListAsync(ct);

        if (systemEditionIds.Count > 0)
        {
            var staleEditionFeatures = await db
                .EditionFeatures.IgnoreQueryFilters()
                .Where(ef =>
                    systemEditionIds.Contains(ef.EditionId)
                    && orphanIds.Contains(ef.FeatureId)
                    && !ef.IsDeleted
                )
                .ToListAsync(ct);

            foreach (var ef in staleEditionFeatures)
            {
                ef.IsActive = false;
                ef.IsDeleted = true;
                ef.DeletedAt = now;
                ef.ModifiedAt = now;
            }
        }

        return orphans.Count;
    }

    private static FeatureValueType ParseValueType(string valueType) =>
        valueType?.Trim().ToLowerInvariant() switch
        {
            "numeric" => FeatureValueType.Numeric,
            "string" => FeatureValueType.Text,
            _ => FeatureValueType.Boolean,
        };

    private static string DeriveModule(string key)
    {
        var dot = key.IndexOf('.');
        return dot > 0 ? key[..dot] : key;
    }
}
