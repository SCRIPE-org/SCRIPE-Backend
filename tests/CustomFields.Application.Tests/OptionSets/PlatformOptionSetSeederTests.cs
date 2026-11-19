using Core.Domain.ReferenceData;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// The vendored reference data landing in the database, through the P-4 option-set aggregate.
///
/// <para>
/// Against the real EF configurations via the in-memory provider, and with a FRESH DbContext per
/// seed run over a shared database name. Reusing one context would let the change tracker answer
/// the second run's reads from memory, and "is a re-run a no-op" would then be a question about the
/// change tracker rather than about the data.
/// </para>
/// </summary>
public class PlatformOptionSetSeederTests
{
    private static readonly DateTime SeededAt = new(2026, 8, 22, 9, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// The seeder always runs with no ambient tenant -- it is startup code, not a request. Platform
    /// rows (TenantId == null) are visible to every caller under BaseDbContext's tenant filter, so
    /// this is also the scope that sees exactly its own rows and nothing else.
    /// </summary>
    private static CustomFieldsDbContext Platform(string db) =>
        CustomFieldsTestDbContextFactory.Create(tenantId: null, databaseName: db);

    private static async Task<IReadOnlyList<PlatformOptionSetSeedResult>> RunAsync(string db)
    {
        await using var context = Platform(db);
        return await PlatformOptionSetSeeder.SeedAsync(context, SeededAt);
    }

    // ── First run ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SeedsEverySetInTheCatalogAsPlatformOwnedAndSystemManaged()
    {
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var sets = await context.OptionSets.ToListAsync();

        sets.Should().HaveCount(3);
        // TenantId == null IS platform ownership in this module -- the same convention CustomField
        // and FieldGroup use, and what makes these inherited by every tenant.
        sets.Should().OnlyContain(s => s.TenantId == null);
        // The one fact TenantId cannot express: platform-owned but not editable, by anyone.
        sets.Should().OnlyContain(s => s.IsSystemManaged);
        sets.Select(s => s.StableKey)
            .Should()
            .BeEquivalentTo(
                PlatformOptionSetCatalog.CountriesStableKey,
                PlatformOptionSetCatalog.CurrenciesStableKey,
                PlatformOptionSetCatalog.LanguagesStableKey
            );
    }

    [Fact]
    public async Task EachSetGetsExactlyOnePublishedVersion()
    {
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var versions = await context.OptionSetVersions.ToListAsync();

        versions.Should().HaveCount(3);
        versions.Should().OnlyContain(v => v.Status == FieldVersionStatus.Published);
        versions.Should().OnlyContain(v => v.VersionNumber == 1);
        versions.Should().OnlyContain(v => v.TenantId == null);
        versions.Should().OnlyContain(v => v.PublishedAtUtc == SeededAt);
        // No user published these. Attributing them to whoever happened to trigger the seed would be
        // a false audit trail.
        versions.Should().OnlyContain(v => v.PublishedBy == null);
    }

    [Fact]
    public async Task CountriesLandAsOneItemPerIsoCodeKeyedByAlpha2()
    {
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var items = await ItemsOfAsync(context, PlatformOptionSetCatalog.CountriesStableKey);

        items.Should().HaveCount(Iso3166.All.Count);
        items
            .Select(i => i.Key)
            .Should()
            .BeEquivalentTo(
                Iso3166.All.Select(c => c.Alpha2),
                options => options.IgnoringCollectionOrder()
            );
        items.Should().OnlyContain(i => i.Status == FieldOptionStatus.Active);
        items.Should().OnlyContain(i => i.TenantId == null);
        // IconKey stays empty: the alpha-2 key already IS the flag identifier every flag asset set
        // in existence is keyed by, so a second naming scheme would just be one nothing renders.
        items.Should().OnlyContain(i => i.IconKey == null);
    }

    [Fact]
    public async Task CurrenciesAndLanguagesLandCompleteToo()
    {
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);

        var currencies = await ItemsOfAsync(context, PlatformOptionSetCatalog.CurrenciesStableKey);
        currencies.Should().HaveCount(Iso4217.All.Count);
        currencies
            .Select(i => i.Key)
            .Should()
            .BeEquivalentTo(
                Iso4217.All.Select(c => c.Code),
                options => options.IgnoringCollectionOrder()
            );

        var languages = await ItemsOfAsync(context, PlatformOptionSetCatalog.LanguagesStableKey);
        languages.Should().HaveCount(Bcp47.AllLanguages.Count);
        languages
            .Select(i => i.Key)
            .Should()
            .BeEquivalentTo(
                Bcp47.AllLanguages.Select(l => l.Subtag),
                options => options.IgnoringCollectionOrder()
            );
    }

    [Fact]
    public async Task SortOrderIsContiguousAndFollowsTheDisplayName()
    {
        // A select that renders in code order rather than name order is the sort of thing nobody
        // reports and everybody notices.
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var items = (await ItemsOfAsync(context, PlatformOptionSetCatalog.CountriesStableKey))
            .OrderBy(i => i.SortOrder)
            .ToList();

        items.Select(i => i.SortOrder).Should().BeEquivalentTo(Enumerable.Range(0, items.Count));
        items.Select(i => i.LabelEn).Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheSetsDescriptionRecordsTheVendoredRevision()
    {
        // So the revision is answerable from the database, not only from the repository -- which is
        // what an administrator looking at an unexpected country list actually has access to.
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var countries = await SetAsync(context, PlatformOptionSetCatalog.CountriesStableKey);
        var languages = await SetAsync(context, PlatformOptionSetCatalog.LanguagesStableKey);

        countries.Description.Should().Contain(ReferenceDataProvenance.CldrJsonTag);
        countries.Description.Should().Contain(ReferenceDataProvenance.CldrLicence);
        languages.Description.Should().Contain(ReferenceDataProvenance.IanaSubtagRegistryFileDate);
    }

    [Fact]
    public async Task EveryItemFitsTheColumnsItWillBeMaterialisedInto()
    {
        // OptionSetItem's widths mirror FieldOption's exactly, because materialisation copies these
        // values straight across. A row that fits here and not there would fail on bind, not on seed.
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var items = await context.OptionSetItems.ToListAsync();

        items.Should().OnlyContain(i => i.Key.Length <= 100);
        items.Should().OnlyContain(i => i.LabelEn.Length <= 200);
        items.Should().OnlyContain(i => i.LabelAr == null || i.LabelAr.Length <= 200);
    }

    [Fact]
    public async Task NoTwoItemsInOneVersionShareAKey()
    {
        // The (OptionSetVersionId, Key) unique index would refuse a duplicate anyway on a real
        // provider; the in-memory provider does not enforce indexes, so the invariant is asserted
        // rather than assumed.
        var db = Guid.NewGuid().ToString("N");

        await RunAsync(db);

        await using var context = Platform(db);
        var items = await context.OptionSetItems.ToListAsync();

        items
            .GroupBy(i => new { i.OptionSetVersionId, i.Key })
            .Should()
            .OnlyContain(g => g.Count() == 1);
    }

    // ── Re-running ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ASecondRunIsANoOp()
    {
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        var second = await RunAsync(db);

        second.Should().OnlyContain(r => r.IsNoOp);
        second.Should().OnlyContain(r => r.Inserted == 0 && r.Updated == 0 && r.Deactivated == 0);
    }

    [Fact]
    public async Task ASecondRunLeavesEveryRowIdenticalRatherThanMerelyEquivalent()
    {
        // Row identity, not row count. A seeder that deleted and re-inserted everything would keep
        // the counts perfect and orphan every FieldOption.OptionSetItemId pointing into the set.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        Dictionary<Guid, Guid> stampsBefore;
        Guid versionIdBefore;
        await using (var before = Platform(db))
        {
            stampsBefore = await before.OptionSetItems.ToDictionaryAsync(
                i => i.Id,
                i => i.ConcurrencyStamp
            );
            versionIdBefore = (await before.OptionSetVersions.FirstAsync()).Id;
        }

        await RunAsync(db);

        await using var after = Platform(db);
        var stampsAfter = await after.OptionSetItems.ToDictionaryAsync(
            i => i.Id,
            i => i.ConcurrencyStamp
        );

        stampsAfter.Should().BeEquivalentTo(stampsBefore);
        (await after.OptionSetVersions.CountAsync()).Should().Be(3);
        (await after.OptionSetVersions.AnyAsync(v => v.Id == versionIdBefore)).Should().BeTrue();
    }

    [Fact]
    public async Task ASecondRunDoesNotMintASecondVersion()
    {
        // The load-bearing consequence of reconciling in place: a new Published version would leave
        // every already-bound field pinned to the old one, so a correction would reach nobody.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        await RunAsync(db);
        await RunAsync(db);

        await using var context = Platform(db);
        (await context.OptionSetVersions.CountAsync()).Should().Be(3);
        (await context.OptionSets.CountAsync()).Should().Be(3);
    }

    // ── A later revision, applied to a populated database ───────────────────────────────────────

    [Fact]
    public async Task ADriftedLabelIsRestoredOnTheSameRow()
    {
        // Stands in for a revision that renames a country: the stored row says one thing, the
        // vendored catalog says another, and the row -- not a replacement for it -- must end up
        // saying what the catalog says.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        Guid rowId;
        await using (var edit = Platform(db))
        {
            var row = await FirstCountryItemAsync(edit, "EG");
            rowId = row.Id;
            row.LabelEn = "Egypt (old name)";
            await edit.SaveChangesAsync();
        }

        var results = await RunAsync(db);

        results
            .Single(r => r.StableKey == PlatformOptionSetCatalog.CountriesStableKey)
            .Updated.Should()
            .Be(1);

        await using var context = Platform(db);
        var restored = await FirstCountryItemAsync(context, "EG");
        restored.Id.Should().Be(rowId);
        restored.LabelEn.Should().Be(Iso3166.ByAlpha2("EG")!.NameEn);
    }

    [Fact]
    public async Task AnItemTheStandardNoLongerCarriesIsDeactivatedNotDeleted()
    {
        // Simulates a withdrawal from the other direction: a code present in the database that the
        // current revision does not list. "AN" is a real historical example -- ISO 3166-1 withdrew it.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        Guid strayId;
        await using (var edit = Platform(db))
        {
            var version = await VersionOfAsync(edit, PlatformOptionSetCatalog.CountriesStableKey);
            var stray = new OptionSetItem
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetVersionId = version.Id,
                Key = "AN",
                LabelEn = "Netherlands Antilles",
                SortOrder = 999,
                Status = FieldOptionStatus.Active,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            strayId = stray.Id;
            edit.OptionSetItems.Add(stray);
            await edit.SaveChangesAsync();
        }

        var results = await RunAsync(db);

        results
            .Single(r => r.StableKey == PlatformOptionSetCatalog.CountriesStableKey)
            .Deactivated.Should()
            .Be(1);

        await using var context = Platform(db);
        var stayed = await context.OptionSetItems.SingleAsync(i => i.Id == strayId);
        stayed.Status.Should().Be(FieldOptionStatus.Deactivated);
        // Still there, still not soft-deleted, still carrying its label -- so a stored value pointing
        // at it keeps resolving and keeps rendering.
        stayed.IsDeleted.Should().BeFalse();
        stayed.LabelEn.Should().Be("Netherlands Antilles");
    }

    [Fact]
    public async Task ARemovedItemIsResurrectedRatherThanDuplicated()
    {
        // Remove() does not hard-delete here: BaseDbContext converts EntityState.Deleted on an
        // ISoftDeletable into Modified with IsDeleted = true. Which is exactly why the seeder has to
        // read soft-deleted rows -- the row still occupies "EG" under the unfiltered
        // (OptionSetVersionId, Key) unique index, so inserting a replacement would fail at
        // SaveChanges, and leaving it deleted would drop the option with nothing able to take its
        // place.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        Guid rowId;
        await using (var edit = Platform(db))
        {
            var row = await FirstCountryItemAsync(edit, "EG");
            rowId = row.Id;
            edit.OptionSetItems.Remove(row);
            await edit.SaveChangesAsync();
        }

        var results = await RunAsync(db);

        results
            .Single(r => r.StableKey == PlatformOptionSetCatalog.CountriesStableKey)
            .Updated.Should()
            .Be(1);

        await using var context = Platform(db);
        var items = await ItemsOfAsync(context, PlatformOptionSetCatalog.CountriesStableKey);
        items.Should().HaveCount(Iso3166.All.Count);
        items.Should().ContainSingle(i => i.Key == "EG").Which.Id.Should().Be(rowId);
    }

    [Fact]
    public async Task AnOlderRevisionIsToppedUpRatherThanRebuilt()
    {
        // The upgrade path from the far end: a deployment already holding a small, stale country list
        // -- written by an earlier revision, or by hand before this seeder existed. The new revision
        // has to add what is missing and correct what drifted, on the rows that are already there.
        var db = Guid.NewGuid().ToString("N");

        Guid egyptId;
        Guid emiratesId;
        await using (var arrange = Platform(db))
        {
            var stale = new OptionSet
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                StableKey = PlatformOptionSetCatalog.CountriesStableKey,
                LabelEn = "Countries",
                // Left editable, as a set created before IsSystemManaged was written would be.
                IsSystemManaged = false,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            var version = new OptionSetVersion
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetId = stale.Id,
                VersionNumber = 1,
                Status = FieldVersionStatus.Published,
                PublishedAtUtc = SeededAt.AddYears(-1),
                ConcurrencyStamp = Guid.NewGuid(),
            };
            var egypt = new OptionSetItem
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetVersionId = version.Id,
                Key = "EG",
                LabelEn = "Egypt, Arab Republic of",
                SortOrder = 0,
                Status = FieldOptionStatus.Active,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            var emirates = new OptionSetItem
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetVersionId = version.Id,
                Key = "AE",
                LabelEn = "United Arab Emirates",
                SortOrder = 1,
                Status = FieldOptionStatus.Active,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            egyptId = egypt.Id;
            emiratesId = emirates.Id;

            arrange.OptionSets.Add(stale);
            arrange.OptionSetVersions.Add(version);
            arrange.OptionSetItems.AddRange(egypt, emirates);
            await arrange.SaveChangesAsync();
        }

        var results = await RunAsync(db);
        var countries = results.Single(r =>
            r.StableKey == PlatformOptionSetCatalog.CountriesStableKey
        );

        countries.SetCreated.Should().BeFalse();
        countries.VersionCreated.Should().BeFalse();
        countries.Inserted.Should().Be(Iso3166.All.Count - 2);
        countries.Deactivated.Should().Be(0);

        await using var context = Platform(db);
        // Three versions total -- one per set, the country set's being the pre-existing one. Topped
        // up in place, so anything already bound to it follows the correction instead of staying
        // pinned to a superseded list.
        (await context.OptionSetVersions.CountAsync())
            .Should()
            .Be(3);

        var items = await ItemsOfAsync(context, PlatformOptionSetCatalog.CountriesStableKey);
        items.Should().HaveCount(Iso3166.All.Count);
        // The two pre-existing rows kept their ids, so any FieldOption materialised from them still
        // resolves -- and the stale label was corrected rather than shadowed by a second row.
        items.Should().ContainSingle(i => i.Key == "EG").Which.Id.Should().Be(egyptId);
        items.Should().ContainSingle(i => i.Key == "AE").Which.Id.Should().Be(emiratesId);
        items.Single(i => i.Key == "EG").LabelEn.Should().Be(Iso3166.ByAlpha2("EG")!.NameEn);
    }

    // ── Repair paths ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ASetLeftEditableByAnEarlierDeploymentIsClosedOnTheNextRun()
    {
        // IsSystemManaged defaults to false, which is the safe default for a migration-backfilled
        // row and the wrong value for a vendored standard. Re-asserting it means a set created before
        // this seeder existed does not stay editable forever.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        await using (var edit = Platform(db))
        {
            var set = await SetAsync(edit, PlatformOptionSetCatalog.CountriesStableKey);
            set.IsSystemManaged = false;
            await edit.SaveChangesAsync();
        }

        await RunAsync(db);

        await using var context = Platform(db);
        (await SetAsync(context, PlatformOptionSetCatalog.CountriesStableKey))
            .IsSystemManaged.Should()
            .BeTrue();
    }

    [Fact]
    public async Task ASoftDeletedSetIsResurrectedRatherThanDuplicated()
    {
        // The (TenantId, StableKey) index has no soft-delete filter, so a deleted set still occupies
        // its key: re-creating it is not possible, and leaving it deleted would hide the standard
        // from every tenant with no way back through the API, which refuses to edit it.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        Guid setId;
        await using (var edit = Platform(db))
        {
            var set = await SetAsync(edit, PlatformOptionSetCatalog.CountriesStableKey);
            setId = set.Id;
            set.IsDeleted = true;
            await edit.SaveChangesAsync();
        }

        await RunAsync(db);

        await using var context = Platform(db);
        var sets = await context
            .OptionSets.Where(s => s.StableKey == PlatformOptionSetCatalog.CountriesStableKey)
            .ToListAsync();

        sets.Should().ContainSingle();
        sets[0].Id.Should().Be(setId);
        sets[0].IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task TwoPublishedVersionsAreRepairedDownToOne()
    {
        // "Exactly one Published per set" has no database constraint behind it -- it is procedural,
        // the same as FieldVersion. Code that depends on the invariant has to be able to restore it.
        var db = Guid.NewGuid().ToString("N");
        await RunAsync(db);

        await using (var edit = Platform(db))
        {
            var set = await SetAsync(edit, PlatformOptionSetCatalog.CountriesStableKey);
            edit.OptionSetVersions.Add(
                new OptionSetVersion
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    OptionSetId = set.Id,
                    VersionNumber = 2,
                    Status = FieldVersionStatus.Published,
                    PublishedAtUtc = SeededAt,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            await edit.SaveChangesAsync();
        }

        await RunAsync(db);

        await using var context = Platform(db);
        var countries = await SetAsync(context, PlatformOptionSetCatalog.CountriesStableKey);
        var versions = await context
            .OptionSetVersions.Where(v => v.OptionSetId == countries.Id)
            .ToListAsync();

        versions.Where(v => v.Status == FieldVersionStatus.Published).Should().ContainSingle();
        // Deprecated, not Archived: fields bound to it are still bound, so its item list must stay
        // interpretable.
        versions.Where(v => v.Status == FieldVersionStatus.Deprecated).Should().ContainSingle();
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────

    private static async Task<OptionSet> SetAsync(
        CustomFieldsDbContext context,
        string stableKey
    ) => await context.OptionSets.SingleAsync(s => s.StableKey == stableKey);

    private static async Task<OptionSetVersion> VersionOfAsync(
        CustomFieldsDbContext context,
        string stableKey
    )
    {
        var set = await SetAsync(context, stableKey);
        return await context.OptionSetVersions.SingleAsync(v =>
            v.OptionSetId == set.Id && v.Status == FieldVersionStatus.Published
        );
    }

    private static async Task<List<OptionSetItem>> ItemsOfAsync(
        CustomFieldsDbContext context,
        string stableKey
    )
    {
        var version = await VersionOfAsync(context, stableKey);
        return await context
            .OptionSetItems.Where(i => i.OptionSetVersionId == version.Id && !i.IsDeleted)
            .ToListAsync();
    }

    private static async Task<OptionSetItem> FirstCountryItemAsync(
        CustomFieldsDbContext context,
        string key
    )
    {
        var version = await VersionOfAsync(context, PlatformOptionSetCatalog.CountriesStableKey);
        return await context.OptionSetItems.SingleAsync(i =>
            i.OptionSetVersionId == version.Id && i.Key == key
        );
    }
}
