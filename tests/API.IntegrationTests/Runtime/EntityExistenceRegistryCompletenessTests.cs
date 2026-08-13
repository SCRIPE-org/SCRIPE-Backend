using Communication.Application;
using Communication.Application.Services;
using Compliance.Application;
using Compliance.Application.Services;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Services;
using Entitlements.Application;
using Entitlements.Application.Services;
using FacilityOperations.Application;
using FacilityOperations.Application.Services;
using FluentAssertions;
using Hrms.Application.Services;
using Identity.Application;
using Identity.Application.Services;
using Integrations.Application;
using Integrations.Application.Services;
using Marketplace.Application;
using Marketplace.Application.Services;
using Media.Application;
using Media.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using OrganizationCore.Application.Services;
using PartyKernel.Application.Services;
using Plugins.Application;
using Plugins.Application.Services;
using ResourceSchedulingBooking.Application;
using ResourceSchedulingBooking.Application.Services;
using WorkManagement.Application;
using WorkManagement.Application.Services;

namespace API.IntegrationTests.Runtime;

/// <summary>
/// Proves the cross-module entity-existence registry (<see cref="IEntityExistenceRegistry"/>)
/// has no silent coverage gaps: every entity-type key registered via
/// <see cref="IEntityTypeCatalog"/> (the type registry) must be answerable by some
/// <see cref="IEntityExistenceChecker"/> (the existence registry). A registered-but-
/// unchecked key would let WorkManagement's OwnerEntityId (or any future consumer)
/// accept a type-valid key whose existence check always silently fails closed --
/// masking what looks like "the id doesn't exist" when the real problem is "nobody
/// wired up a checker for this type yet."
///
/// The type registry is built via the real Core.Application DI entry point plus each Phase
/// 2B+ module's own Application-layer DI entry point -- CoreEntityTypeCatalog hard-codes the
/// original 20 keys directly, but WorkManagement/FacilityOperations/ResourceSchedulingBooking/
/// Identity/Compliance/Integrations/Entitlements/Communication/Media/Marketplace/Plugins each
/// ship their own IEntityTypeCatalog and only self-register it via their own AddXApplication()
/// (no database, no HTTP host, no Docker -- same lightweight pattern as
/// <see cref="RuntimeArchitectureTests"/>; verified none of the 11 AddXApplication() calls
/// below need IConfiguration or touch a DbContext -- that only happens one layer up, in each
/// module's Infrastructure-layer AddXModule(), which this test deliberately never calls).
/// The checkers themselves are constructed directly with null repositories -- HandledKeys
/// is populated from constructor-literal strings and never touches them, and DI-activating
/// the real checkers here would require also standing up all 42 entities' Infrastructure-
/// layer repositories (real DbContexts), which is exactly the live-database dependency this
/// test is designed to avoid.
/// </summary>
public sealed class EntityExistenceRegistryCompletenessTests
{
    private static IEntityTypeRegistry BuildPopulatedTypeRegistry()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        // CoreEntityTypeCatalog (registered above) only carries the original 20 keys.
        // Each Phase 2B+ module ships its own IEntityTypeCatalog and self-registers it
        // via its own AddXApplication() -- without calling these too, registry.GetAll()
        // below could only ever return the original 20 keys, making
        // EveryRegisteredEntityType_HasAnExistenceChecker vacuous for all of this phase's
        // new keys (a real typo in any of the catalogs, e.g. "identity.admn",
        // would silently pass). Application-layer only, deliberately not the
        // Infrastructure-layer AddXModule() -- no IConfiguration, no DbContext.
        services.AddWorkManagementApplication();
        services.AddFacilityOperationsApplication();
        services.AddResourceSchedulingBookingApplication();
        services.AddIdentityApplication();
        services.AddComplianceApplication();
        services.AddIntegrationsApplication();
        services.AddEntitlementsApplication();
        services.AddCommunicationApplication();
        services.AddMediaApplication();
        services.AddMarketplaceApplication();
        services.AddPluginsApplication();

        using var provider = services.BuildServiceProvider();
        provider.InitializeEntityTypeCatalogs();
        return provider.GetRequiredService<IEntityTypeRegistry>();
    }

    private static List<IEntityExistenceChecker> AllCheckers() =>
    [
        new OrganizationCoreEntityExistenceChecker(null!, null!, null!, null!, null!, null!),
        new PartyKernelEntityExistenceChecker(null!, null!, null!, null!, null!, null!, null!),
        new HrmsEntityExistenceChecker(null!, null!, null!, null!, null!, null!, null!),
        new WorkManagementEntityExistenceChecker(null!),
        new FacilityOperationsEntityExistenceChecker(null!, null!, null!),
        new ResourceSchedulingBookingEntityExistenceChecker(null!, null!, null!, null!),
        new IdentityEntityExistenceChecker(null!),
        new ComplianceEntityExistenceChecker(null!, null!),
        new IntegrationsEntityExistenceChecker(null!, null!),
        new EntitlementsEntityExistenceChecker(null!, null!, null!, null!),
        new CommunicationEntityExistenceChecker(null!),
        new MediaEntityExistenceChecker(null!, null!),
        new MarketplaceEntityExistenceChecker(null!),
        new PluginsEntityExistenceChecker(null!),
    ];

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryRegisteredEntityType_HasAnExistenceChecker()
    {
        var typeRegistry = BuildPopulatedTypeRegistry();
        var checkers = AllCheckers();

        var registeredKeys = typeRegistry.GetAll().Select(t => t.Key).ToList();
        var handledKeys = checkers.SelectMany(c => c.HandledKeys).ToList();

        // Sanity checks on the test's own setup -- if either collection is empty the
        // assertion below would pass vacuously and prove nothing.
        registeredKeys.Should().NotBeEmpty("CoreEntityTypeCatalog should have registered the foundation/2A entity types");
        handledKeys.Should().NotBeEmpty("OrganizationCore/PartyKernel/Hrms should each have registered a checker");

        var uncovered = registeredKeys.Except(handledKeys, StringComparer.OrdinalIgnoreCase).ToList();
        uncovered.Should().BeEmpty(
            "every entity-type key registered in IEntityTypeRegistry must have a matching " +
            "IEntityExistenceChecker, or a polymorphic reference to that type (e.g. WorkManagement's " +
            "OwnerEntityId) would silently and permanently fail existence validation");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void NoTwoCheckers_ClaimTheSameKey()
    {
        // A duplicate claim is ambiguous: EntityExistenceRegistry dispatches to whichever
        // checker DI happens to enumerate first, silently ignoring the other -- exactly the
        // kind of bug this test suite exists to catch before it reaches production.
        var duplicates = AllCheckers()
            .SelectMany(c => c.HandledKeys)
            .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        duplicates.Should().BeEmpty("each entity-type key must be claimed by exactly one IEntityExistenceChecker");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public async Task ExistenceRegistry_FailsClosed_ForAnUnregisteredOrUncheckedKey()
    {
        // Defense in depth: even if a caller skips the IEntityTypeRegistry.IsRegistered
        // gate, asking the existence registry about a bogus key must return false, never
        // throw or default to true. Proves the "no arbitrary user-supplied entity type
        // can bypass validation" requirement independent of any single module's handler.
        var existenceRegistry = new EntityExistenceRegistry(AllCheckers());

        var result = await existenceRegistry.ExistsAsync(
            "not-a-real-entity-type", Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        result.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryRegisteredEntityType_HasANonEmptyPermissionResource()
    {
        // Defense in depth alongside EntityTypeRegistry.Register's own fail-fast throw:
        // proves the real, DI-wired CoreEntityTypeCatalog actually supplies one for every
        // key it registers, not just that the registry *would* reject a bad call.
        var typeRegistry = BuildPopulatedTypeRegistry();

        var withoutResource = typeRegistry.GetAll()
            .Where(t => string.IsNullOrWhiteSpace(t.PermissionResource))
            .Select(t => t.Key)
            .ToList();

        withoutResource.Should().BeEmpty(
            "every registered entity type must supply a non-empty PermissionResource, or " +
            "custom-field value reads/writes for that type have no permission to authorize against");
    }
}
