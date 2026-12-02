using AstraFlow.Assertions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Xunit;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// The materialiser is where every P-4 decision is actually enforced, so this is where they are
/// pinned: copied per version rather than shared, provenance-driven so local options survive,
/// item-keyed so a rebind cannot orphan a stored value, and deactivate-never-delete on removal.
/// </summary>
public class OptionSetMaterialiserTests
{
    private static readonly Guid VersionId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    private static OptionSetItem Item(
        string key,
        string label = "L",
        int order = 0,
        FieldOptionStatus status = FieldOptionStatus.Active,
        string? colour = null,
        string? icon = null,
        string? labelAr = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            LabelEn = label,
            LabelAr = labelAr,
            Color = colour,
            IconKey = icon,
            SortOrder = order,
            Status = status,
        };

    private static FieldOption Owned(
        OptionSetItem source,
        string? label = null,
        int? order = null,
        FieldOptionStatus? status = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            FieldVersionId = VersionId,
            OptionSetItemId = source.Id,
            Key = source.Key,
            LabelEn = label ?? source.LabelEn,
            LabelAr = source.LabelAr,
            Color = source.Color,
            IconKey = source.IconKey,
            SortOrder = order ?? source.SortOrder,
            Status = status ?? source.Status,
        };

    private static FieldOption Local(string key, string label = "Local") =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            FieldVersionId = VersionId,
            OptionSetItemId = null,
            Key = key,
            LabelEn = label,
            Status = FieldOptionStatus.Active,
        };

    private static MaterialisationPlan Plan(
        IReadOnlyList<FieldOption> existing,
        IReadOnlyList<OptionSetItem> items
    ) => OptionSetMaterialiser.Plan(existing, items, VersionId, TenantId);

    // ── First bind ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void A_first_bind_inserts_every_item()
    {
        var items = new[] { Item("eg", "Egypt", 0), Item("sa", "Saudi Arabia", 1) };

        var plan = Plan([], items);

        plan.ToInsert.Should().HaveCount(2);
        plan.ToUpdate.Should().BeEmpty();
        plan.ToDeactivate.Should().BeEmpty();
        plan.ToInsert.Select(o => o.Key).Should().BeEquivalentTo(["eg", "sa"]);
    }

    [Fact]
    public void Inserted_rows_carry_the_binding_field_tenant_not_the_set_tenant()
    {
        // This is the entire mechanism by which copying keeps tenants isolated. A platform set
        // (TenantId null) bound by a tenant's field must produce rows stamped with THAT tenant.
        var plan = OptionSetMaterialiser.Plan([], [Item("eg")], VersionId, TenantId);

        plan.ToInsert.Should().ContainSingle().Which.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public void Inserted_rows_record_their_provenance()
    {
        var item = Item("eg");

        var plan = Plan([], [item]);

        plan.ToInsert.Should().ContainSingle().Which.OptionSetItemId.Should().Be(item.Id);
    }

    [Fact]
    public void Inserted_rows_belong_to_the_target_field_version()
    {
        Plan([], [Item("eg")])
            .ToInsert.Should()
            .ContainSingle()
            .Which.FieldVersionId.Should()
            .Be(VersionId);
    }

    // ── Hand-authored options are untouchable ─────────────────────────────────────────────────

    [Fact]
    public void Hand_authored_options_are_never_touched_and_are_counted()
    {
        var mine = Local("my_own");
        var items = new[] { Item("eg") };

        var plan = Plan([mine], items);

        plan.PreservedLocalCount.Should().Be(1);
        plan.ToUpdate.Should().NotContain(mine);
        plan.ToDeactivate.Should().NotContain(mine);
        plan.ToInsert.Should().NotContain(mine);
    }

    [Fact]
    public void A_hand_authored_option_is_not_deactivated_when_the_set_shrinks_to_nothing()
    {
        // The regression this guards: treating "not in the incoming items" as "remove it", which
        // would silently wipe every local addition on any rebind.
        var mine = Local("my_own");
        var previously = Item("eg");

        var plan = Plan([mine, Owned(previously)], []);

        plan.ToDeactivate.Should().HaveCount(1);
        plan.ToDeactivate.Should().NotContain(mine);
        mine.Status.Should().Be(FieldOptionStatus.Active);
    }

    // ── Collisions are refused, not worked around ───────────────────────────────────────────

    [Fact]
    public void A_local_option_sharing_an_incoming_key_is_reported_as_a_collision()
    {
        var collisions = OptionSetMaterialiser.FindLocalKeyCollisions(
            [Local("eg"), Local("other")],
            [Item("eg"), Item("sa")]
        );

        collisions.Should().BeEquivalentTo(["eg"]);
    }

    [Fact]
    public void Collision_detection_ignores_case_because_the_unique_index_may_too()
    {
        OptionSetMaterialiser
            .FindLocalKeyCollisions([Local("EG")], [Item("eg")])
            .Should()
            .HaveCount(1);
    }

    [Fact]
    public void A_set_owned_row_with_the_same_key_is_not_a_collision()
    {
        // It is the same row being reconciled, not a clash. Reporting it would make every rebind
        // fail.
        var item = Item("eg");

        OptionSetMaterialiser.FindLocalKeyCollisions([Owned(item)], [item]).Should().BeEmpty();
    }

    // ── Reconcile on rebind ──────────────────────────────────────────────────────────────────

    [Fact]
    public void A_drifted_label_is_updated_in_place_so_stored_values_keep_resolving()
    {
        var item = Item("eg", "Egypt");
        var row = Owned(item, label: "Old name");
        var originalId = row.Id;

        var plan = Plan([row], [item]);

        plan.ToUpdate.Should().ContainSingle().Which.Should().BeSameAs(row);
        row.Id.Should().Be(originalId, "a delete-and-recreate would orphan every ValueOptionId");
        row.LabelEn.Should().Be("Egypt");
    }

    [Fact]
    public void An_identical_row_is_left_untouched()
    {
        var item = Item("eg", "Egypt");

        var plan = Plan([Owned(item)], [item]);

        plan.Untouched.Should().HaveCount(1);
        plan.ToUpdate.Should().BeEmpty();
        plan.IsNoOp.Should().BeTrue();
    }

    [Fact]
    public void A_row_is_matched_by_provenance_not_by_key_so_a_corrected_key_follows()
    {
        // An item's key can be fixed in the set. Keying the match on Key would lose the row and
        // insert a duplicate; keying on OptionSetItemId follows the correction.
        var item = Item("eg", "Egypt");
        var row = Owned(item);
        item.Key = "egy";

        var plan = Plan([row], [item]);

        plan.ToInsert.Should().BeEmpty();
        plan.ToUpdate.Should().ContainSingle().Which.Key.Should().Be("egy");
    }

    [Fact]
    public void A_reorder_is_an_update()
    {
        var item = Item("eg", "Egypt", order: 5);

        Plan([Owned(item, order: 0)], [item]).ToUpdate.Should().HaveCount(1);
    }

    /// <summary>
    /// One case per property NeedsUpdate compares. Added after mutation testing showed that
    /// disabling the Color, LabelAr or IconKey comparison individually survived every test -- the
    /// suite happened to cover LabelEn, Key, SortOrder and Status and nothing else. Silently failing
    /// to propagate an Arabic label or an icon is a real defect in a bilingual product, and it is the
    /// kind that surfaces as "the platform changed the set but my field still shows the old text".
    /// </summary>
    public static TheoryData<string, Action<OptionSetItem>> DriftCases() =>
        new()
        {
            { nameof(OptionSetItem.Key), i => i.Key = "changed" },
            { nameof(OptionSetItem.LabelEn), i => i.LabelEn = "Changed" },
            { nameof(OptionSetItem.LabelAr), i => i.LabelAr = "تم التغيير" },
            { nameof(OptionSetItem.Color), i => i.Color = "red" },
            { nameof(OptionSetItem.IconKey), i => i.IconKey = "flag-eg" },
            { nameof(OptionSetItem.SortOrder), i => i.SortOrder = 99 },
            { nameof(OptionSetItem.Status), i => i.Status = FieldOptionStatus.Deactivated },
        };

    [Theory]
    [MemberData(nameof(DriftCases))]
    public void Every_compared_property_is_detected_and_propagated(
        string property,
        Action<OptionSetItem> drift
    )
    {
        // Start fully populated, so each case changes exactly one property away from a row that
        // already matched on all of them.
        var item = Item("eg", "Egypt", order: 1, colour: "blue", icon: "flag", labelAr: "مصر");
        var row = Owned(item);

        drift(item);

        Plan([row], [item])
            .ToUpdate.Should()
            .ContainSingle("drift in {0} must be detected", property);

        // Detected is not enough -- the value has to actually reach the row.
        var expected = typeof(OptionSetItem).GetProperty(property)!.GetValue(item);
        var actual = typeof(FieldOption).GetProperty(property)!.GetValue(row);
        actual.Should().Be(expected, "drift in {0} must be propagated, not just noticed", property);
    }

    [Fact]
    public void A_row_matching_on_every_property_is_still_untouched()
    {
        // The counterweight to the theory above: with every property populated and equal, nothing is
        // reported. Without this, "always report drift" would pass the theory.
        var item = Item("eg", "Egypt", order: 1, colour: "blue", icon: "flag", labelAr: "مصر");

        var plan = Plan([Owned(item)], [item]);

        plan.ToUpdate.Should().BeEmpty();
        plan.Untouched.Should().HaveCount(1);
        plan.IsNoOp.Should().BeTrue();
    }

    [Theory]
    [InlineData(FieldOptionStatus.Deactivated)]
    [InlineData(FieldOptionStatus.Deleted)]
    public void A_status_change_on_the_item_propagates(FieldOptionStatus target)
    {
        var item = Item("eg", "Egypt", status: target);
        var row = Owned(item, status: FieldOptionStatus.Active);

        Plan([row], [item]).ToUpdate.Should().ContainSingle();
        row.Status.Should().Be(target);
    }

    // ── Removal ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void A_removed_item_deactivates_its_row_and_never_deletes_it()
    {
        // A stored value still points here. FieldOptionStatus.Deleted requires an explicit
        // remap-or-blank decision per referencing value, which a rebind may not take on an admin's
        // behalf.
        var gone = Item("xx", "Removed");
        var row = Owned(gone);

        var plan = Plan([row], [Item("eg")]);

        plan.ToDeactivate.Should().ContainSingle().Which.Should().BeSameAs(row);
        row.Status.Should().Be(FieldOptionStatus.Deactivated);
        row.Status.Should().NotBe(FieldOptionStatus.Deleted);
    }

    [Fact]
    public void A_plan_that_only_deactivates_is_not_a_no_op()
    {
        // Found by mutation testing: dropping ToDeactivate from IsNoOp survived every other test,
        // because the idempotence test below counts ToDeactivate directly and never asks IsNoOp.
        // A caller that skips saving when IsNoOp is true would silently discard the deactivations,
        // leaving removed options still Active on the field while the set says otherwise.
        var gone = Item("xx");

        var plan = Plan([Owned(gone)], []);

        plan.ToInsert.Should().BeEmpty();
        plan.ToUpdate.Should().BeEmpty();
        plan.ToDeactivate.Should().HaveCount(1);
        plan.IsNoOp.Should().BeFalse();
    }

    [Fact]
    public void A_plan_that_only_inserts_is_not_a_no_op()
    {
        // Found by mutation testing: dropping ToInsert from IsNoOp survived, because the first-bind
        // test counts ToInsert directly and never asks IsNoOp. A caller skipping the save when
        // IsNoOp is true would bind a set and materialise nothing.
        var plan = Plan([], [Item("eg")]);

        plan.ToInsert.Should().HaveCount(1);
        plan.IsNoOp.Should().BeFalse();
    }

    [Fact]
    public void A_plan_that_only_updates_is_not_a_no_op()
    {
        // Same gap, other branch: a rebind that only needed to refresh labels would be skipped
        // entirely, leaving bound fields showing text the set no longer says.
        var item = Item("eg", "Egypt");
        var plan = Plan([Owned(item, label: "Stale")], [item]);

        plan.ToUpdate.Should().HaveCount(1);
        plan.IsNoOp.Should().BeFalse();
    }

    [Fact]
    public void Rebinding_twice_is_a_no_op_the_second_time()
    {
        var gone = Item("xx");
        var row = Owned(gone);

        Plan([row], []).ToDeactivate.Should().HaveCount(1);
        // Already deactivated, so the repeat produces nothing at all -- asserted through IsNoOp as
        // well as the list, since IsNoOp is what a caller actually branches on.
        var repeat = Plan([row], []);
        repeat.ToDeactivate.Should().BeEmpty();
        repeat.IsNoOp.Should().BeTrue();
    }

    // ── Determinism ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Incoming_item_order_does_not_affect_the_plan()
    {
        // Ordering by the item's own SortOrder rather than by list position means a caller reading
        // items in an arbitrary order still gets a stable plan.
        var a = Item("a", "A", order: 2);
        var b = Item("b", "B", order: 1);

        var forward = Plan([], [a, b]).ToInsert.Select(o => o.Key).ToList();
        var reversed = Plan([], [b, a]).ToInsert.Select(o => o.Key).ToList();

        forward.Should().BeEquivalentTo(reversed);
        forward.Should().BeEquivalentTo(["b", "a"]);
    }

    [Fact]
    public void Items_sharing_a_sort_order_are_ordered_by_key()
    {
        var plan = Plan([], [Item("z", order: 0), Item("a", order: 0)]);

        plan.ToInsert.Select(o => o.Key).Should().Equal(["a", "z"]);
    }

    [Fact]
    public void An_empty_set_against_an_empty_field_is_a_no_op()
    {
        Plan([], []).IsNoOp.Should().BeTrue();
    }
}
