using AwesomeAssertions;
using CatalogPricing.Infrastructure.Providers;

namespace CatalogPricing.Application.Tests.Providers;

/// <summary>
/// Verifies <see cref="CatalogPricingPermissionProvider"/> emits the proper Decision Register D-02
/// form (<c>{module-kebab}.{capability}.{view|manage}</c>) rather than the generic-CRUD shape
/// ResourceSchedulingBooking shipped in Slice A/B, and that the natural key the real
/// <c>PermissionSeeder</c> builds (<c>$"{Resource}.{Action}"</c>,
/// <c>Identity.Infrastructure.Persistence.Seeding.PermissionSeeder.SyncDefinitionsAsync</c>)
/// resolves to exactly the literal strings the Architecture Map §10.1 and Journey 2 specify.
/// </summary>
public class CatalogPricingPermissionProviderTests
{
    private readonly CatalogPricingPermissionProvider _sut = new();

    [Fact]
    public void ModuleName_IsCatalogPricing()
    {
        _sut.ModuleName.Should().Be("CatalogPricing");
    }

    [Fact]
    public void GetPermissions_ReturnsExactlyTwelveDefinitions()
    {
        // 10 base capabilities (Architecture Map §10.1 catalog-pricing.* list) + 2 sensitive
        // capabilities that belong to this module (override-price, view-commercials).
        _sut.GetPermissions().Should().HaveCount(12);
    }

    [Fact]
    public void EveryDefinition_UsesProperD02Form_ModuleDashCapabilityDashViewOrManage()
    {
        foreach (var def in _sut.GetPermissions())
        {
            var key = $"{def.Resource}.{def.Action}";

            key.Should()
                .StartWith(
                    "catalog-pricing.",
                    $"'{key}' must be namespaced under the catalog-pricing module prefix (D-02)"
                );
            key.Should()
                .MatchRegex(
                    @"^catalog-pricing\.[a-z][a-z-]*\.(view|manage)$",
                    $"'{key}' must be exactly {{module-kebab}}.{{capability}}.{{view|manage}} — no generic CRUD verbs"
                );
            def.RequiredModule.Should().Be("CatalogPricing");
        }
    }

    [Fact]
    public void CalculateQuote_IsView_MatchingJourney2sLiteralPermissionLine()
    {
        // Product Journey and Experience Map, Journey 2: "catalog-pricing.calculate-quote.view".
        var def = _sut.GetPermissions()
            .Single(d => d.Resource == "catalog-pricing.calculate-quote");
        def.Action.Should().Be("view");
    }

    [Theory]
    [InlineData("catalog-pricing.create-catalog-item", "manage")]
    [InlineData("catalog-pricing.publish-offering", "manage")]
    [InlineData("catalog-pricing.create-price-book-version", "manage")]
    [InlineData("catalog-pricing.set-price-rule", "manage")]
    [InlineData("catalog-pricing.calculate-quote", "view")]
    [InlineData("catalog-pricing.apply-contract-rate", "manage")]
    [InlineData("catalog-pricing.validate-eligibility", "view")]
    [InlineData("catalog-pricing.apply-discount-tax", "manage")]
    [InlineData("catalog-pricing.snapshot-price", "manage")]
    [InlineData("catalog-pricing.retire-offering", "manage")]
    [InlineData("catalog-pricing.override-price", "manage")]
    [InlineData("catalog-pricing.view-commercials", "view")]
    public void EachArchitectureMapCapability_ResolvesToItsExactExpectedKey(
        string resource,
        string action
    )
    {
        var def = _sut.GetPermissions().SingleOrDefault(d => d.Resource == resource);

        def.Should()
            .NotBeNull($"capability '{resource}' from Architecture Map §10.1 must be declared");
        def!.Action.Should().Be(action);
        $"{def.Resource}.{def.Action}".Should().Be($"{resource}.{action}");
    }

    [Fact]
    public void SensitiveCapabilities_OverridePriceAndViewCommercials_AreNotFoldedIntoManage()
    {
        // Architecture Map §10.1: "Each is its own capability, never folded into a broad `manage`."
        var resources = _sut.GetPermissions().Select(d => d.Resource).ToList();

        resources.Should().Contain("catalog-pricing.override-price");
        resources.Should().Contain("catalog-pricing.view-commercials");
        // And neither collapses into a bare "catalog-pricing.manage" capability.
        resources.Should().NotContain("catalog-pricing.manage");
    }

    [Fact]
    public void NoDefinition_UsesTheDriftedGenericCrudShape_ResourceSchedulingBookingShipped()
    {
        // D-02 2026-08-08 changelog: CatalogPricing/Finance use proper D-02 form, unlike
        // ResourceSchedulingBooking's generic-CRUD drift (Resource: "schedulable-resources",
        // Action: "view"/"create"/"update"/"delete"). None of these four generic verbs should
        // appear as this module's Action.
        var genericCrudVerbs = new[] { "create", "update", "delete" };
        _sut.GetPermissions()
            .Select(d => d.Action)
            .Should()
            .NotContain(a => genericCrudVerbs.Contains(a));
    }

    [Fact]
    public void AllDefinitions_HaveNonEmptyEnglishAndArabicNamesAndDescriptions()
    {
        foreach (var def in _sut.GetPermissions())
        {
            def.NameEn.Should().NotBeNullOrWhiteSpace();
            def.NameAr.Should().NotBeNullOrWhiteSpace();
            def.DescriptionEn.Should().NotBeNullOrWhiteSpace();
            def.DescriptionAr.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void NoDuplicateResourceActionKeys()
    {
        var keys = _sut.GetPermissions().Select(d => $"{d.Resource}.{d.Action}").ToList();
        keys.Should().OnlyHaveUniqueItems();
    }
}
