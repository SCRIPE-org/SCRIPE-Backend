using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds platform-owned, system-managed option sets from reference data catalogs
/// (ISO 3166-1 countries, ISO 4217 currencies, BCP 47 languages).
///
/// Idempotent by reconciliation: compares stored data against current definitions
/// and commits only additions, updates, or deactivations.
/// All platform sets are owned at system level with TenantId = null and IsSystemManaged = true.
/// </summary>
public static class PlatformOptionSetSeeder
{
    /// <summary>
    /// Reconciles every set in <see cref="PlatformOptionSetCatalog"/>.
    /// Safe to call during application startup.
    /// </summary>
    public static async Task<IReadOnlyList<PlatformOptionSetSeedResult>> SeedAsync(
        CustomFieldsDbContext context,
        DateTime utcNow,
        ILogger? logger = null,
        CancellationToken ct = default
    )
    {
        var results = new List<PlatformOptionSetSeedResult>();

        foreach (var spec in PlatformOptionSetCatalog.All())
        {
            results.Add(await SeedOneAsync(context, spec, utcNow, ct));
        }

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(ct);
        }

        foreach (var r in results)
        {
            if (r.IsNoOp)
            {
                logger?.LogDebug(
                    "Platform option set {StableKey} already matches the vendored revision ({Count} items)",
                    r.StableKey,
                    r.Unchanged
                );
                continue;
            }

            logger?.LogInformation(
                "Platform option set {StableKey}: set created {SetCreated}, version created "
                    + "{VersionCreated}, {Inserted} added, {Updated} updated, {Deactivated} "
                    + "deactivated, {Unchanged} unchanged",
                r.StableKey,
                r.SetCreated,
                r.VersionCreated,
                r.Inserted,
                r.Updated,
                r.Deactivated,
                r.Unchanged
            );
        }

        return results;
    }

    private static async Task<PlatformOptionSetSeedResult> SeedOneAsync(
        CustomFieldsDbContext context,
        PlatformOptionSetSpec spec,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var set = await context.OptionSets.FirstOrDefaultAsync(
            s => s.TenantId == null && s.StableKey == spec.StableKey,
            ct
        );

        var setCreated = false;

        if (set is null)
        {
            set = new OptionSet
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                StableKey = spec.StableKey,
                LabelEn = spec.LabelEn,
                LabelAr = spec.LabelAr,
                Description = spec.Description,
                IsSystemManaged = true,
                ConcurrencyStamp = Guid.NewGuid(),
            };

            await context.OptionSets.AddAsync(set, ct);
            setCreated = true;
        }
        else
        {
            ApplySetMetadata(set, spec);
        }

        var (version, versionCreated) = setCreated
            ? (NewPublishedVersion(context, set, 1, utcNow), true)
            : await EnsurePublishedVersionAsync(context, set, utcNow, ct);

        List<OptionSetItem> existing =
            setCreated || versionCreated
                ? []
                : await context
                    .OptionSetItems.Where(i => i.OptionSetVersionId == version.Id)
                    .ToListAsync(ct);

        var plan = PlatformOptionSetReconciler.Plan(existing, spec.Items, version.Id);

        if (plan.ToInsert.Count > 0)
        {
            await context.OptionSetItems.AddRangeAsync(plan.ToInsert, ct);
        }

        if (!setCreated && context.Entry(set).State == EntityState.Modified)
        {
            set.ConcurrencyStamp = Guid.NewGuid();
        }

        return new PlatformOptionSetSeedResult(
            spec.StableKey,
            setCreated,
            versionCreated,
            plan.ToInsert.Count,
            plan.ToUpdate.Count,
            plan.ToDeactivate.Count,
            plan.Untouched.Count
        );
    }

    /// <summary>
    /// Synchronizes the option set root entity metadata with the catalog specification.
    /// </summary>
    private static void ApplySetMetadata(OptionSet set, PlatformOptionSetSpec spec)
    {
        set.IsDeleted = false;
        set.DeletedAt = null;
        set.DeletedBy = null;

        set.LabelEn = spec.LabelEn;
        set.LabelAr = spec.LabelAr;
        set.Description = spec.Description;
        set.IsSystemManaged = true;
    }

    /// <summary>
    /// Finds or provisions the active published version for the option set.
    /// </summary>
    private static async Task<(OptionSetVersion Version, bool Created)> EnsurePublishedVersionAsync(
        CustomFieldsDbContext context,
        OptionSet set,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var versions = await context
            .OptionSetVersions.Where(v => v.OptionSetId == set.Id)
            .ToListAsync(ct);

        var published = versions
            .Where(v => !v.IsDeleted && v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .ToList();

        if (published.Count > 1)
        {
            foreach (var superseded in published.Skip(1))
            {
                superseded.Status = FieldVersionStatus.Deprecated;
                superseded.ConcurrencyStamp = Guid.NewGuid();
            }
        }

        if (published.Count > 0)
        {
            return (published[0], false);
        }

        var nextNumber = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNumber) + 1;
        return (NewPublishedVersion(context, set, nextNumber, utcNow), true);
    }

    /// <summary>
    /// Creates a new published version directly for platform system option sets.
    /// </summary>
    private static OptionSetVersion NewPublishedVersion(
        CustomFieldsDbContext context,
        OptionSet set,
        int versionNumber,
        DateTime utcNow
    )
    {
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = set.Id,
            VersionNumber = versionNumber,
            Status = FieldVersionStatus.Published,
            PublishedAtUtc = utcNow,
            PublishedBy = null,
            ConcurrencyStamp = Guid.NewGuid(),
        };

        context.OptionSetVersions.Add(version);
        return version;
    }
}
