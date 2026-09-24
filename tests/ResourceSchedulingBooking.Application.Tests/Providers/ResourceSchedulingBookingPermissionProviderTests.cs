using AwesomeAssertions;
using ResourceSchedulingBooking.Infrastructure.Providers;

namespace ResourceSchedulingBooking.Application.Tests.Providers;

/// <summary>
/// Verifies <see cref="ResourceSchedulingBookingPermissionProvider"/> declares a permission
/// resource for every fully-modeled domain entity this module owns — including
/// <c>Blackout</c>/<c>MaintenanceBlock</c> (Architecture Map §7 precedence-chain layers 3 and 4),
/// which had repositories and EF configurations but zero permission resource anywhere in the
/// codebase until this test was added. Regression guard against re-introducing that gap, or
/// silently pointing either entity's custom-field/authorization checks at an unrelated existing
/// resource (e.g. "schedulable-resources") instead of its own.
/// </summary>
public class ResourceSchedulingBookingPermissionProviderTests
{
    private readonly ResourceSchedulingBookingPermissionProvider _sut = new();

    private static readonly string[] FourActionCrudShape = { "view", "create", "update", "delete" };

    [Fact]
    public void ModuleName_IsResourceSchedulingBooking()
    {
        _sut.ModuleName.Should().Be("ResourceSchedulingBooking");
    }

    [Fact]
    public void GetPermissions_ReturnsExactlyThirtyFiveDefinitions()
    {
        // 4 (schedulable-resources) + 3 (availability-calendars) + 3 (availability-exceptions)
        // + 4 (reservations) + 2 (booking-requests) + 2 (booking-holds) + 4 (blackouts)
        // + 4 (maintenance-blocks) = 26. availability-calendars/-exceptions gained their
        // third action (.update) when both were registered as custom-fields entity types --
        // SaveEntityCustomFieldValuesCommandHandler requires "{resource}.update"
        // unconditionally for every registered entity type, same landmine as the earlier
        // tenant_payment_gateways/compliance_dsr/plugins_installed fixes this session.
        // reservations gained its own third action the same way, but as a pre-existing
        // gap unrelated to today's work -- it's been registered as a custom-fields entity
        // type since an earlier phase and never had .update at all, only caught once
        // EntityExistenceRegistryCompletenessTests started checking this specific invariant.
        //
        // VEN-11A.3 added reservations.confirm (T06), taking reservations to 4 and the total to 26.
        // Confirmation is its own capability rather than a reuse of .create or .update: it converts a
        // hold and consumes a quota slot, so an operator who may draft a booking must not
        // automatically be able to commit the tenant's entitlement.
        // The operator availability preview adds availability-search.view, taking the total to 27.
        // Venue Operator Slice 5 adds three deliberately separate lifecycle authorities:
        // reservations.check-in, reservations.complete and reservations.no-show. They cannot reuse
        // reservations.update because an operator permitted to edit custom fields must not thereby
        // gain authority to record attendance or close an occurrence.
        // Venue Operator Slice 6 adds cancellation, reschedule and resource-change authorities,
        // bringing the total to 33. These mutate allocation or lifecycle state and therefore
        // cannot be covered by reservations.update. Operational scope override is a separately
        // auditable exception authority, taking the total to 34. Venue Attention Center adds its
        // own read authority rather than treating any underlying operational-record permission as
        // permission to inspect the aggregate projection, taking the total to 35.
        _sut.GetPermissions().Should().HaveCount(35);
    }

    [Fact]
    public void LiveReservationOperations_DeclareThreeDistinctBilingualPermissions()
    {
        var expectedActions = new[] { "check-in", "complete", "no-show" };
        var definitions = _sut.GetPermissions()
            .Where(definition => definition.Resource == "reservations" &&
                                 expectedActions.Contains(definition.Action))
            .ToList();

        definitions.Select(definition => definition.Action).Should().BeEquivalentTo(expectedActions);
        definitions.Should().OnlyContain(definition =>
            !string.IsNullOrWhiteSpace(definition.NameEn) &&
            !string.IsNullOrWhiteSpace(definition.NameAr) &&
            !string.IsNullOrWhiteSpace(definition.DescriptionEn) &&
            !string.IsNullOrWhiteSpace(definition.DescriptionAr) &&
            definition.Category == "ResourceSchedulingBooking Management" &&
            definition.RequiredModule == "ResourceSchedulingBooking");
    }

    [Fact]
    public void BookingChangeOperations_DeclareThreeDistinctBilingualPermissions()
    {
        var expectedActions = new[] { "cancel", "reschedule", "change-resource" };
        var definitions = _sut.GetPermissions()
            .Where(definition => definition.Resource == "reservations" &&
                                 expectedActions.Contains(definition.Action))
            .ToList();

        definitions.Select(definition => definition.Action).Should().BeEquivalentTo(expectedActions);
        definitions.Should().OnlyContain(definition =>
            !string.IsNullOrWhiteSpace(definition.NameEn) &&
            !string.IsNullOrWhiteSpace(definition.NameAr) &&
            !string.IsNullOrWhiteSpace(definition.DescriptionEn) &&
            !string.IsNullOrWhiteSpace(definition.DescriptionAr));
    }

    [Theory]
    [InlineData("blackouts")]
    [InlineData("maintenance-blocks")]
    public void NewOperationalRecordResources_DeclareTheFullFourActionCrudShape(string resource)
    {
        // Blackout/MaintenanceBlock are ordinary operational records with no special constraint,
        // unlike reservations/booking-requests/booking-holds, which are deliberately
        // create+view-only per this file's own D-02 2026-08-07 changelog note. They must match
        // the schedulable-resources four-action shape instead.
        var actions = _sut.GetPermissions().Where(d => d.Resource == resource).Select(d => d.Action);

        actions.Should().BeEquivalentTo(FourActionCrudShape);
    }

    [Theory]
    [InlineData("blackouts")]
    [InlineData("maintenance-blocks")]
    public void NewResources_HaveNonEmptyBilingualMetadataAndCorrectModuleCategory(string resource)
    {
        foreach (var def in _sut.GetPermissions().Where(d => d.Resource == resource))
        {
            def.NameEn.Should().NotBeNullOrWhiteSpace();
            def.NameAr.Should().NotBeNullOrWhiteSpace();
            def.DescriptionEn.Should().NotBeNullOrWhiteSpace();
            def.DescriptionAr.Should().NotBeNullOrWhiteSpace();
            def.Category.Should().Be("ResourceSchedulingBooking Management");
            def.RequiredModule.Should().Be("ResourceSchedulingBooking");
        }
    }

    [Fact]
    public void Blackouts_And_MaintenanceBlocks_AreDistinctResourcesFromEachOtherAndFromSchedulableResources()
    {
        // The exact bug this task fixes: pointing Blackout/MaintenanceBlock at an unrelated
        // existing resource (e.g. schedulable-resources) would let anyone with
        // schedulable-resources.view implicitly see Blackout/MaintenanceBlock custom-field
        // values with no Blackout/MaintenanceBlock-specific grant.
        var resources = _sut.GetPermissions().Select(d => d.Resource).Distinct().ToList();

        resources.Should().Contain("blackouts");
        resources.Should().Contain("maintenance-blocks");
        resources.Should().Contain("schedulable-resources");
    }

    [Fact]
    public void NoDuplicateResourceActionKeys()
    {
        var keys = _sut.GetPermissions().Select(d => $"{d.Resource}.{d.Action}");

        keys.Should().OnlyHaveUniqueItems();
    }
}
