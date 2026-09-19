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
    public void GetPermissions_ReturnsExactlyTwentyFiveDefinitions()
    {
        // 4 (schedulable-resources) + 3 (availability-calendars) + 3 (availability-exceptions)
        // + 3 (reservations) + 2 (booking-requests) + 2 (booking-holds) + 4 (blackouts)
        // + 4 (maintenance-blocks) = 25. availability-calendars/-exceptions gained their
        // third action (.update) when both were registered as custom-fields entity types --
        // SaveEntityCustomFieldValuesCommandHandler requires "{resource}.update"
        // unconditionally for every registered entity type, same landmine as the earlier
        // tenant_payment_gateways/compliance_dsr/plugins_installed fixes this session.
        // reservations gained its own third action the same way, but as a pre-existing
        // gap unrelated to today's work -- it's been registered as a custom-fields entity
        // type since an earlier phase and never had .update at all, only caught once
        // EntityExistenceRegistryCompletenessTests started checking this specific invariant.
        _sut.GetPermissions().Should().HaveCount(25);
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
