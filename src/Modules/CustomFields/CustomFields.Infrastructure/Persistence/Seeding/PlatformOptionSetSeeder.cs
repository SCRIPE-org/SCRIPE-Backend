using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>What one set's seed run did. Returned for logging, and asserted on by the tests.</summary>
/// <param name="SetCreated">True when the option set itself did not exist yet.</param>
/// <param name="VersionCreated">
/// True when a Published version had to be created. Expected on the first run and essentially never
/// again -- a later revision reconciles the existing Published version rather than minting one.
/// </param>
/// <param name="Deactivated">
/// Items whose code the standard withdrew. Worth logging loudly: it is the only outcome here that
/// changes what an end user is offered.
/// </param>
public sealed record PlatformOptionSetSeedResult(
    string StableKey,
    bool SetCreated,
    bool VersionCreated,
    int Inserted,
    int Updated,
    int Deactivated,
    int Unchanged)
{
    /// <summary>True when the database already matched the vendored revision exactly.</summary>
    public bool IsNoOp =>
        !SetCreated && !VersionCreated && Inserted == 0 && Updated == 0 && Deactivated == 0;
}

/// <summary>
/// Seeds the platform-owned, system-managed option sets built from the vendored reference data --
/// ISO 3166-1, ISO 4217 and BCP 47 -- through the P-4 option-set aggregate rather than around it.
///
/// <para>
/// <b>Idempotent by construction, not by a guard.</b> There is no "have I run before" flag and no
/// "seed only if the table is empty" shortcut -- the second is what makes most seeders unable to
/// ship a data revision at all. Instead every run reconciles: it computes what the vendored revision
/// says, compares it to what is stored, and writes only the difference. A run against an unchanged
/// revision produces no tracked modifications and therefore no SaveChanges, which the tests assert
/// by row identity rather than by row count.
/// </para>
///
/// <para>
/// <b>Ownership.</b> Every row written here has <c>TenantId == null</c> -- platform-owned, inherited
/// by every tenant, the same convention <c>CustomField</c> and <c>FieldGroup</c> use -- and every set
/// has <c>IsSystemManaged = true</c>, which is what makes it read-only to tenants AND to Super
/// Admins through the admin API. Those two fields together are exactly the case vendored standards
/// need, and they are why this seeder can safely be the only writer.
/// </para>
///
/// <para>
/// <b>Why the DbContext directly and not the repositories.</b> The option-set repositories layer on
/// a soft-delete exclusion and are shaped for request-scoped reads; this seeder must see
/// soft-deleted rows on three tables at once (their keys are still occupied by the unfiltered unique
/// indexes) and must hold everything it touches tracked in a single save. Every other module seeder
/// in this repository takes the DbContext for the same reason.
/// </para>
/// </summary>
public static class PlatformOptionSetSeeder
{
    /// <summary>
    /// Reconciles every set in <see cref="PlatformOptionSetCatalog"/>. Safe to call on every
    /// startup.
    /// </summary>
    /// <param name="utcNow">
    /// Passed in rather than read from the clock, so a test can assert what was stamped and so this
    /// stays consistent with <c>PublishOptionSetVersionCommandHandler</c>, which takes
    /// <c>IDateTimeProvider</c>.
    /// </param>
    public static async Task<IReadOnlyList<PlatformOptionSetSeedResult>> SeedAsync(
        CustomFieldsDbContext context,
        DateTime utcNow,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        var results = new List<PlatformOptionSetSeedResult>();

        foreach (var spec in PlatformOptionSetCatalog.All())
        {
            results.Add(await SeedOneAsync(context, spec, utcNow, ct));
        }

        // One save for all three sets. Partial application is the failure mode worth avoiding: a
        // half-seeded country list is worse than an unseeded one, because the next run would see a
        // populated set and reconcile against a truncated baseline.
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
                    r.StableKey, r.Unchanged);
                continue;
            }

            logger?.LogInformation(
                "Platform option set {StableKey}: set created {SetCreated}, version created "
                    + "{VersionCreated}, {Inserted} added, {Updated} updated, {Deactivated} "
                    + "deactivated, {Unchanged} unchanged",
                r.StableKey, r.SetCreated, r.VersionCreated,
                r.Inserted, r.Updated, r.Deactivated, r.Unchanged);
        }

        return results;
    }

    private static async Task<PlatformOptionSetSeedResult> SeedOneAsync(
        CustomFieldsDbContext context,
        PlatformOptionSetSpec spec,
        DateTime utcNow,
        CancellationToken ct)
    {
        // TenantId == null spelled out rather than relying on the ambient filter. The filter admits
        // platform rows to every caller, so a tenant-owned set with the same StableKey would also
        // come back -- the create handler refuses that shadowing today, but this seeder must not
        // depend on another handler's guard to know which row is its own.
        // Soft-deleted rows are deliberately visible: there is no global IsDeleted filter, and the
        // (TenantId, StableKey) index counts a soft-deleted row, so a deleted set has to be
        // resurrected rather than re-created.
        var set = await context.OptionSets
            .FirstOrDefaultAsync(s => s.TenantId == null && s.StableKey == spec.StableKey, ct);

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

        // Tracked, and including soft-deleted rows -- see PlatformOptionSetReconciler.Plan's
        // parameter doc for why the deleted ones have to be visible.
        List<OptionSetItem> existing = setCreated || versionCreated
            ? []
            : await context.OptionSetItems
                .Where(i => i.OptionSetVersionId == version.Id)
                .ToListAsync(ct);

        var plan = PlatformOptionSetReconciler.Plan(existing, spec.Items, version.Id);

        if (plan.ToInsert.Count > 0)
        {
            await context.OptionSetItems.AddRangeAsync(plan.ToInsert, ct);
        }

        // Nothing is called on ToUpdate or ToDeactivate: the reconciler mutated those rows in place
        // and they are tracked, so EF's own change detection has already picked them up. Calling
        // Update() would additionally mark untouched properties dirty on some providers.

        // The set's own stamp rotates only when the set row itself changed. Rotating it because an
        // item moved would make every run a write and defeat the no-op property.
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
            plan.Untouched.Count);
    }

    /// <summary>
    /// Brings a stored set's metadata back in line with the catalog, including its revision stamp
    /// and its system-managed flag.
    ///
    /// <para>
    /// <c>IsSystemManaged</c> is re-asserted rather than assumed. It defaults to false -- the safe
    /// default for a row a migration backfills -- so a set created before this seeder existed, or by
    /// a hand-written script, would be editable through the admin API. Re-asserting it closes the
    /// set on the next startup instead of leaving a vendored standard permanently editable.
    /// </para>
    /// </summary>
    private static void ApplySetMetadata(OptionSet set, PlatformOptionSetSpec spec)
    {
        // A soft-deleted platform set still occupies its stable key, so re-creating it is impossible;
        // resurrection is the only way back.
        set.IsDeleted = false;
        set.DeletedAt = null;
        set.DeletedBy = null;

        set.LabelEn = spec.LabelEn;
        set.LabelAr = spec.LabelAr;
        // Carries the source, licence and revision -- so bumping the vendored data updates what an
        // administrator reads in the admin surface, not only what the repository holds.
        set.Description = spec.Description;
        set.IsSystemManaged = true;
    }

    /// <summary>
    /// The version this seeder reconciles into: the highest-numbered Published version of the set,
    /// created if the set has none.
    ///
    /// <para>
    /// Multiple Published versions restore to one, the same repair
    /// <c>PublishOptionSetVersionCommandHandler</c> performs. "Exactly one Published per set" is a
    /// procedural invariant with no database constraint behind it, so the code that depends on it
    /// has to be able to fix it rather than assume it.
    /// </para>
    /// </summary>
    private static async Task<(OptionSetVersion Version, bool Created)> EnsurePublishedVersionAsync(
        CustomFieldsDbContext context,
        OptionSet set,
        DateTime utcNow,
        CancellationToken ct)
    {
        // Soft-deleted versions are included on purpose: the (OptionSetId, VersionNumber) unique
        // index has no filter, so a soft-deleted v1 still occupies 1 and the next number has to
        // clear it.
        var versions = await context.OptionSetVersions
            .Where(v => v.OptionSetId == set.Id)
            .ToListAsync(ct);

        var published = versions
            .Where(v => !v.IsDeleted && v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .ToList();

        if (published.Count > 1)
        {
            foreach (var superseded in published.Skip(1))
            {
                // Deprecated, not Archived: fields bound to it are still bound, so its item list
                // must stay interpretable -- the distinction PublishOptionSetVersionCommandHandler
                // documents.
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
    /// Creates the set's Published version directly, without a Draft step.
    ///
    /// <para>
    /// The Draft step exists so a human can review an item list before it goes live. There is no
    /// human here and nothing to review: the list is whatever the vendored revision says, and a
    /// Draft nobody publishes would leave the set unbindable. <c>PublishedBy</c> stays null for the
    /// same reason -- no user did this.
    /// </para>
    /// </summary>
    private static OptionSetVersion NewPublishedVersion(
        CustomFieldsDbContext context,
        OptionSet set,
        int versionNumber,
        DateTime utcNow)
    {
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            // Denormalized from the parent set: null, because a platform set's versions are
            // platform-owned too.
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
