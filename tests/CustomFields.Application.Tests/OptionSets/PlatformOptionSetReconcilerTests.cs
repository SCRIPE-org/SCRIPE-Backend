using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence.Seeding;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// The revision rules for a vendored platform option set, tested against plain objects -- the same
/// separation <c>OptionSetMaterialiserTests</c> keeps, and for the same reason: these are decisions,
/// not queries, and a decision tested through a DbContext is a decision tested through two things at
/// once.
///
/// <para>
/// What "a later revision" means concretely: countries get renamed (Turkey to Türkiye), currencies
/// get redenominated (SLL to SLE), codes get withdrawn (AN, the Netherlands Antilles). Each of those
/// is a case below.
/// </para>
/// </summary>
public class PlatformOptionSetReconcilerTests
{
    private static readonly Guid VersionId = Guid.NewGuid();

    private static OptionSetItem Stored(
        string key,
        string labelEn = "Label",
        string? labelAr = null,
        int sortOrder = 0,
        FieldOptionStatus status = FieldOptionStatus.Active,
        bool deleted = false
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetVersionId = VersionId,
            Key = key,
            LabelEn = labelEn,
            LabelAr = labelAr,
            SortOrder = sortOrder,
            Status = status,
            IsDeleted = deleted,
            ConcurrencyStamp = Guid.NewGuid(),
        };

    private static PlatformOptionSetItemSpec Desired(
        string key,
        string labelEn = "Label",
        string? labelAr = null,
        int sortOrder = 0
    ) => new(key, labelEn, labelAr, sortOrder);

    // ── First run ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AnEmptyVersionTakesTheWholeRevisionAsInserts()
    {
        var plan = PlatformOptionSetReconciler.Plan(
            [],
            [Desired("EG", "Egypt", "مصر"), Desired("AE", "United Arab Emirates", "الإمارات", 1)],
            VersionId
        );

        plan.ToInsert.Should().HaveCount(2);
        plan.ToUpdate.Should().BeEmpty();
        plan.ToDeactivate.Should().BeEmpty();
        plan.IsNoOp.Should().BeFalse();

        var egypt = plan.ToInsert.Single(i => i.Key == "EG");
        egypt.OptionSetVersionId.Should().Be(VersionId);
        egypt.LabelEn.Should().Be("Egypt");
        egypt.LabelAr.Should().Be("مصر");
        egypt.Status.Should().Be(FieldOptionStatus.Active);
        // Platform-owned. A binding tenant's field materialises this into its OWN FieldOption row
        // stamped with its own tenant -- that copy is what keeps tenants isolated, so the source item
        // itself must belong to nobody.
        egypt.TenantId.Should().BeNull();
    }

    // ── Re-running the same revision ─────────────────────────────────────────────────────────────

    [Fact]
    public void RerunningTheSameRevisionIsANoOp()
    {
        // THE IDEMPOTENCE PROPERTY. Not "harmless to re-run" -- literally nothing to do, which is
        // what lets the seeder skip its save entirely.
        var stored = Stored("EG", "Egypt", "مصر");

        var plan = PlatformOptionSetReconciler.Plan(
            [stored],
            [Desired("EG", "Egypt", "مصر")],
            VersionId
        );

        plan.IsNoOp.Should().BeTrue();
        plan.Untouched.Should().ContainSingle().Which.Should().BeSameAs(stored);
    }

    [Fact]
    public void RerunningDoesNotRotateTheConcurrencyStampOfAnUnchangedRow()
    {
        // A rotated stamp is a write. If an unchanged row's stamp moved, every run would be a write
        // and "re-running is free" would be false however clean the row counts looked.
        var stored = Stored("EG", "Egypt");
        var stampBefore = stored.ConcurrencyStamp;

        PlatformOptionSetReconciler.Plan([stored], [Desired("EG", "Egypt")], VersionId);

        stored.ConcurrencyStamp.Should().Be(stampBefore);
    }

    // ── A later revision ────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ARenamedCountryUpdatesTheSameRowRatherThanReplacingIt()
    {
        // Turkey became Türkiye in ISO 3166-1 in 2022. The row's identity is "TR", which did not
        // change -- so the id must survive, because every materialised FieldOption points at it by
        // OptionSetItemId and every stored value points at those.
        var stored = Stored("TR", "Turkey");
        var idBefore = stored.Id;

        var plan = PlatformOptionSetReconciler.Plan(
            [stored],
            [Desired("TR", "Türkiye")],
            VersionId
        );

        plan.ToUpdate.Should().ContainSingle().Which.Should().BeSameAs(stored);
        plan.ToInsert.Should().BeEmpty();
        plan.ToDeactivate.Should().BeEmpty();
        stored.Id.Should().Be(idBefore);
        stored.LabelEn.Should().Be("Türkiye");
    }

    [Fact]
    public void ANewCodeIsInsertedWithoutDisturbingTheExistingRows()
    {
        var existing = Stored("EG", "Egypt");

        var plan = PlatformOptionSetReconciler.Plan(
            [existing],
            [Desired("EG", "Egypt"), Desired("SS", "South Sudan", null, 1)],
            VersionId
        );

        plan.ToInsert.Should().ContainSingle().Which.Key.Should().Be("SS");
        plan.Untouched.Should().ContainSingle().Which.Should().BeSameAs(existing);
    }

    /// <summary>
    /// <b>The withdrawal rule, and the answer to "what happens when an item disappears from a newer
    /// revision".</b> Deactivated. Never deleted, never soft-deleted.
    /// </summary>
    [Fact]
    public void AWithdrawnCodeIsDeactivatedAndItsRowSurvives()
    {
        // AN was the Netherlands Antilles until ISO 3166-1 withdrew it in 2010.
        var withdrawn = Stored("AN", "Netherlands Antilles");
        var idBefore = withdrawn.Id;

        var plan = PlatformOptionSetReconciler.Plan(
            [withdrawn, Stored("CW", "Curaçao")],
            [Desired("CW", "Curaçao")],
            VersionId
        );

        plan.ToDeactivate.Should().ContainSingle().Which.Should().BeSameAs(withdrawn);
        withdrawn.Status.Should().Be(FieldOptionStatus.Deactivated);

        // The three things that make this non-destructive:
        withdrawn.Id.Should().Be(idBefore); // FieldOption.OptionSetItemId still resolves
        withdrawn.IsDeleted.Should().BeFalse(); // the repositories still return it
        withdrawn.LabelEn.Should().Be("Netherlands Antilles"); // it still renders on old values
    }

    [Fact]
    public void AnAlreadyDeactivatedWithdrawnCodeIsNotTouchedAgain()
    {
        // Otherwise every run after a withdrawal would re-write the same row forever, and the no-op
        // property would hold only for sets that had never lost a code.
        var withdrawn = Stored("AN", "Netherlands Antilles", status: FieldOptionStatus.Deactivated);
        var stampBefore = withdrawn.ConcurrencyStamp;

        var plan = PlatformOptionSetReconciler.Plan([withdrawn], [], VersionId);

        plan.IsNoOp.Should().BeTrue();
        plan.ToDeactivate.Should().BeEmpty();
        withdrawn.ConcurrencyStamp.Should().Be(stampBefore);
    }

    [Fact]
    public void AReinstatedCodeComesBackOnItsOriginalRow()
    {
        // ISO 3166-1 has reinstated codes before. Reactivating the existing row is not merely tidier
        // than inserting a second one -- the (OptionSetVersionId, Key) unique index would refuse the
        // insert, and every value stored against the original row would be stranded.
        var deactivated = Stored(
            "AN",
            "Netherlands Antilles",
            status: FieldOptionStatus.Deactivated
        );
        var idBefore = deactivated.Id;

        var plan = PlatformOptionSetReconciler.Plan(
            [deactivated],
            [Desired("AN", "Netherlands Antilles")],
            VersionId
        );

        plan.ToInsert.Should().BeEmpty();
        plan.ToUpdate.Should().ContainSingle().Which.Should().BeSameAs(deactivated);
        deactivated.Status.Should().Be(FieldOptionStatus.Active);
        deactivated.Id.Should().Be(idBefore);
    }

    [Fact]
    public void ASoftDeletedRowWhoseCodeIsStillCurrentIsResurrected()
    {
        // The unfiltered (OptionSetVersionId, Key) unique index counts a soft-deleted row, so its key
        // is still occupied: inserting a replacement would fail at SaveChanges, and leaving it deleted
        // would drop the option with nothing able to take its place.
        var deleted = Stored("EG", "Egypt", deleted: true);

        var plan = PlatformOptionSetReconciler.Plan([deleted], [Desired("EG", "Egypt")], VersionId);

        plan.ToInsert.Should().BeEmpty();
        plan.ToUpdate.Should().ContainSingle().Which.Should().BeSameAs(deleted);
        deleted.IsDeleted.Should().BeFalse();
        deleted.DeletedAt.Should().BeNull();
        deleted.DeletedBy.Should().BeNull();
    }

    [Fact]
    public void AReorderedRevisionUpdatesSortOrderInPlace()
    {
        // A revision that inserts a country alphabetically shifts every later row's index. Those are
        // updates, not a reason to rebuild the list.
        var stored = Stored("EG", "Egypt", sortOrder: 60);

        PlatformOptionSetReconciler.Plan([stored], [Desired("EG", "Egypt", null, 61)], VersionId);

        stored.SortOrder.Should().Be(61);
    }

    [Fact]
    public void ArabicLabelsBeingAddedByALaterRevisionCountsAsDrift()
    {
        // CLDR gains translations. A row stored before the Arabic label existed must pick it up, or
        // an Arabic-language tenant keeps reading English for that one entry forever.
        var stored = Stored("EG", "Egypt", labelAr: null);

        var plan = PlatformOptionSetReconciler.Plan(
            [stored],
            [Desired("EG", "Egypt", "مصر")],
            VersionId
        );

        plan.ToUpdate.Should().ContainSingle();
        stored.LabelAr.Should().Be("مصر");
    }

    [Fact]
    public void KeysAreMatchedCaseInsensitively()
    {
        // Matching the write paths: OptionSetItemValidation and the materialiser's collision check are
        // both case-insensitive, so a case-sensitive match here would produce a duplicate-key failure
        // at SaveChanges rather than a comparison difference.
        var stored = Stored("eg", "Egypt");

        var plan = PlatformOptionSetReconciler.Plan([stored], [Desired("EG", "Egypt")], VersionId);

        plan.ToInsert.Should().BeEmpty();
        plan.IsNoOp.Should().BeTrue();
    }

    [Fact]
    public void TheWholeRevisionDisappearingDeactivatesEverythingAndDeletesNothing()
    {
        // Not a scenario any real revision produces -- it is the blast radius of a broken generator.
        // Even then, no row is removed and no stored value is orphaned.
        var rows = new[] { Stored("EG"), Stored("AE"), Stored("SA") };

        var plan = PlatformOptionSetReconciler.Plan(rows, [], VersionId);

        plan.ToDeactivate.Should().HaveCount(3);
        rows.Should().OnlyContain(r => !r.IsDeleted);
        rows.Should().OnlyContain(r => r.Status == FieldOptionStatus.Deactivated);
    }
}
