using AstraFlow.Assertions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Xunit;

namespace CustomFields.Application.Tests.Domain;

/// <summary>
/// Pins the four decisions taken before P-4's schema was written. Each is a choice that compiles
/// either way and that a later edit could quietly reverse, so each gets an assertion rather than
/// only a doc comment.
/// </summary>
public class OptionSetEntityShapeTests
{
    [Fact]
    public void An_option_set_is_not_system_managed_by_default()
    {
        // The safe default for a row a migration backfills. A set wrongly marked system-managed
        // becomes uneditable with no route back through the API; one wrongly left editable is merely
        // as editable as every set that exists today.
        new OptionSet()
            .IsSystemManaged.Should()
            .BeFalse();
    }

    [Fact]
    public void Ownership_is_derived_from_TenantId_and_is_not_a_stored_enum()
    {
        // Decision: no OptionSetOwnership enum. Every existing tenant guard in this module reads
        // TenantId, so a second stored copy of the same fact would be a source of truth those guards
        // could silently disagree with. IsSystemManaged carries the one thing TenantId cannot say.
        //
        // Asserted by reflection because the failure mode is someone ADDING the enum property back,
        // which no other test would notice.
        var names = typeof(OptionSet).GetProperties().Select(p => p.Name).ToList();

        names.Should().NotContain("Ownership");
        names.Should().Contain("TenantId");
        names.Should().Contain("IsSystemManaged");
    }

    [Fact]
    public void An_option_set_version_starts_as_a_draft()
    {
        // A version that defaulted to Published would be bindable before anyone reviewed its items.
        new OptionSetVersion()
            .Status.Should()
            .Be(FieldVersionStatus.Draft);
    }

    [Fact]
    public void An_option_set_item_starts_active()
    {
        new OptionSetItem().Status.Should().Be(FieldOptionStatus.Active);
    }

    [Fact]
    public void The_version_lifecycle_vocabulary_is_reused_not_duplicated()
    {
        // Decision: reuse FieldVersionStatus and FieldOptionStatus rather than minting parallel
        // enums, so this module keeps one version vocabulary and one option vocabulary. A future
        // OptionSetVersionStatus/OptionSetItemStatus would be the drift this asserts against.
        typeof(OptionSetVersion)
            .GetProperty("Status")!
            .PropertyType.Should()
            .Be(typeof(FieldVersionStatus));

        typeof(OptionSetItem)
            .GetProperty("Status")!
            .PropertyType.Should()
            .Be(typeof(FieldOptionStatus));
    }

    [Fact]
    public void Every_option_set_entity_carries_its_own_concurrency_stamp_pre_seeded()
    {
        // A stamp left at Guid.Empty until first save makes the first optimistic-concurrency check
        // vacuous, since two concurrent creates would both present Guid.Empty.
        new OptionSet()
            .ConcurrencyStamp.Should()
            .NotBe(Guid.Empty);
        new OptionSetVersion().ConcurrencyStamp.Should().NotBe(Guid.Empty);
        new OptionSetItem().ConcurrencyStamp.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void All_three_entities_are_tenant_aware_so_the_ambient_filter_applies()
    {
        // BaseDbContext.ApplyTenantFilters keys on the PRESENCE of a Guid/Guid? TenantId property,
        // not on the interface -- so the property is what actually matters and is asserted first.
        // The interface is asserted too, because it is what a reader looks for.
        foreach (
            var t in new[] { typeof(OptionSet), typeof(OptionSetVersion), typeof(OptionSetItem) }
        )
        {
            t.GetProperty("TenantId")!.PropertyType.Should().Be(typeof(Guid?), t.Name);
            typeof(Core.Domain.Abstractions.ITenantAwareEntity)
                .IsAssignableFrom(t)
                .Should()
                .BeTrue(t.Name);
        }
    }
}
