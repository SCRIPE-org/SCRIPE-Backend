using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Seeding;
using Xunit;

namespace Core.Application.Tests;

public sealed class ProviderSeederParityTests
{
    private static readonly List<Assembly> ProviderAssemblies = new()
    {
        typeof(Identity.Infrastructure.Providers.IdentityFeatureProvider).Assembly,
        typeof(Media.Infrastructure.Providers.MediaFeatureProvider).Assembly,
        typeof(Entitlements.Infrastructure.Providers.EntitlementsFeatureProvider).Assembly,
        typeof(Compliance.Infrastructure.Providers.ComplianceFeatureProvider).Assembly,
        typeof(Hrms.Infrastructure.Providers.HrmsFeatureProvider).Assembly,
        typeof(OrganizationCore.Infrastructure.Providers.OrganizationCoreFeatureProvider).Assembly,
        typeof(PartyKernel.Infrastructure.Providers.PartyKernelFeatureProvider).Assembly,
        typeof(CustomFields.Infrastructure.Providers.CustomFieldsFeatureProvider).Assembly,
        typeof(WorkManagement.Infrastructure.Providers.WorkManagementFeatureProvider).Assembly,
        typeof(Integrations.Infrastructure.Providers.IntegrationsFeatureProvider).Assembly,
        typeof(Communication.Infrastructure.Providers.CommunicationFeatureProvider).Assembly,
        typeof(Plugins.Infrastructure.Providers.PluginsFeatureProvider).Assembly,
        typeof(Marketplace.Infrastructure.Providers.MarketplaceFeatureProvider).Assembly,
        typeof(Analytics.Infrastructure.Providers.AnalyticsFeatureProvider).Assembly,
        typeof(CRM.Infrastructure.Providers.CRMFeatureProvider).Assembly,
        typeof(Venue.Infrastructure.Providers.VenueFeatureProvider).Assembly,
        typeof(Finance.Infrastructure.Providers.FinanceFeatureProvider).Assembly,
        typeof(CatalogPricing.Infrastructure.Providers.CatalogPricingFeatureProvider).Assembly,
        typeof(DataTransfer.Infrastructure.Providers.DataTransferFeatureProvider).Assembly,
        typeof(Academy.Infrastructure.DependencyInjection).Assembly,
        typeof(SportsCore.Infrastructure.DependencyInjection).Assembly,
    };

    private static Dictionary<string, Feature> BuildDummyFeatureLookup(
        List<FeatureDefinition> definedFeatures
    )
    {
        return definedFeatures.ToDictionary(
            f => f.Key,
            f => new Feature
            {
                Id = Guid.NewGuid(),
                Name = f.Key,
                DisplayNameEn = f.NameEn,
                DisplayNameAr = f.NameAr,
                Description = f.DescriptionEn,
                ValueType = f.ValueType.Equals("String", StringComparison.OrdinalIgnoreCase)
                    ? FeatureValueType.Text
                    : Enum.Parse<FeatureValueType>(f.ValueType),
                DefaultValue = f.DefaultValue,
                IsMarketingOnly = f.IsMarketingOnly,
            }
        );
    }

    private static List<FeatureDefinition> GetAllDefinedFeatures()
    {
        var providerTypes = ProviderAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModuleFeatureProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .ToList();

        var definedFeatures = new List<FeatureDefinition>();
        foreach (var type in providerTypes)
        {
            try
            {
                var provider = (IModuleFeatureProvider)Activator.CreateInstance(type)!;
                definedFeatures.AddRange(provider.GetFeatures());
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to instantiate provider {type.FullName}",
                    ex
                );
            }
        }

        return definedFeatures;
    }

    [Fact]
    public void AllDefinedFeatures_MustBePresentInEveryBaseEditionFeatureMatrixExactlyOnce()
    {
        // Arrange
        var definedFeatures = GetAllDefinedFeatures();
        var definedFeatureKeys = definedFeatures.Select(f => f.Key).ToHashSet();
        definedFeatureKeys.Should().NotBeEmpty("there should be defined features in the modules.");

        var dummyFeatureLookup = BuildDummyFeatureLookup(definedFeatures);

        // Fetch each matrix from EditionSeeder static helper methods, including all 4 Sports editions
        var matrices = new Dictionary<string, List<EditionFeature>>
        {
            ["Free"] = EditionSeeder.GetFreeFeatureValues(dummyFeatureLookup),
            ["Standard"] = EditionSeeder.GetStandardFeatureValues(dummyFeatureLookup),
            ["Enterprise"] = EditionSeeder.GetEnterpriseFeatureValues(dummyFeatureLookup),
            ["ErpFree"] = EditionSeeder.GetErpFreeFeatureValues(dummyFeatureLookup),
            ["ErpStandard"] = EditionSeeder.GetErpStandardFeatureValues(dummyFeatureLookup),
            ["SportsStarter"] = EditionSeeder.GetSportsStarterFeatureValues(dummyFeatureLookup),
            ["SportsPro"] = EditionSeeder.GetSportsProFeatureValues(dummyFeatureLookup),
            ["SportsUltra"] = EditionSeeder.GetSportsUltraFeatureValues(dummyFeatureLookup),
            ["SportsEnterprise"] = EditionSeeder.GetSportsEnterpriseFeatureValues(
                dummyFeatureLookup
            ),
            ["EnterpriseCore"] = EditionSeeder.GetEnterpriseCoreFeatureValues(dummyFeatureLookup),
            ["EnterpriseCommerce"] = EditionSeeder.GetEnterpriseCommerceFeatureValues(
                dummyFeatureLookup
            ),
            ["InternalSovereign"] = EditionSeeder.GetInternalSovereignFeatureValues(
                dummyFeatureLookup
            ),
        };

        // Populate Feature navigation property on all EditionFeatures since BuildFeatures only sets FeatureId
        foreach (var pair in matrices)
        {
            foreach (var ef in pair.Value)
            {
                ef.Feature = dummyFeatureLookup.Values.First(f => f.Id == ef.FeatureId);
            }
        }

        var errors = new List<string>();

        // Act
        foreach (var pair in matrices)
        {
            var matrixName = pair.Key;
            var seededFeatures = pair.Value;

            // 1. Check for duplicates in the matrix
            var duplicates = seededFeatures
                .GroupBy(f => f.Feature.Name)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicates.Any())
            {
                errors.Add(
                    $"Edition matrix '{matrixName}' contains duplicate feature keys: {string.Join(", ", duplicates)}"
                );
            }

            // 2. Check for missing defined feature keys in the matrix
            var seededKeys = seededFeatures.Select(f => f.Feature.Name).ToHashSet();
            var missingKeys = definedFeatureKeys.Where(k => !seededKeys.Contains(k)).ToList();
            if (missingKeys.Any())
            {
                errors.Add(
                    $"Edition matrix '{matrixName}' is missing defined feature keys: {string.Join(", ", missingKeys)}"
                );
            }

            // 3. Check for unknown/stale feature keys in the matrix
            var unknownKeys = seededKeys.Where(k => !definedFeatureKeys.Contains(k)).ToList();
            if (unknownKeys.Any())
            {
                errors.Add(
                    $"Edition matrix '{matrixName}' contains unknown/stale feature keys not defined by any IModuleFeatureProvider: {string.Join(", ", unknownKeys)}"
                );
            }
        }

        // Assert
        errors
            .Should()
            .BeEmpty(
                "every base edition feature matrix must map every provider feature key exactly once with no duplicates, and no stale keys."
            );
    }

    [Theory]
    [InlineData("SportsStarter")]
    [InlineData("SportsPro")]
    [InlineData("SportsUltra")]
    [InlineData("SportsEnterprise")]
    public void AllSportsEditions_MustHaveCrmEnabledAndUncappedLimits(string sportsEditionKey)
    {
        // Arrange
        var definedFeatures = GetAllDefinedFeatures();
        var dummyFeatureLookup = BuildDummyFeatureLookup(definedFeatures);

        List<EditionFeature> features = sportsEditionKey switch
        {
            "SportsStarter" => EditionSeeder.GetSportsStarterFeatureValues(dummyFeatureLookup),
            "SportsPro" => EditionSeeder.GetSportsProFeatureValues(dummyFeatureLookup),
            "SportsUltra" => EditionSeeder.GetSportsUltraFeatureValues(dummyFeatureLookup),
            "SportsEnterprise" => EditionSeeder.GetSportsEnterpriseFeatureValues(
                dummyFeatureLookup
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(sportsEditionKey)),
        };

        foreach (var ef in features)
        {
            ef.Feature = dummyFeatureLookup.Values.First(f => f.Id == ef.FeatureId);
        }

        var featuresByName = features.ToDictionary(f => f.Feature.Name, f => f.Value);

        // Assert: CRM must be enabled across all sports editions
        featuresByName.Should().ContainKey("CRM.Enabled");
        featuresByName["CRM.Enabled"]
            .Should()
            .Be("true", $"{sportsEditionKey} must have CRM.Enabled set to true");

        // Assert: Uncapped Leads & Opportunities quotas (-1)
        featuresByName.Should().ContainKey("CRM.MaxLeads");
        featuresByName["CRM.MaxLeads"]
            .Should()
            .Be("-1", $"{sportsEditionKey} must have uncapped CRM.MaxLeads (-1)");

        featuresByName.Should().ContainKey("CRM.MaxOpportunities");
        featuresByName["CRM.MaxOpportunities"]
            .Should()
            .Be("-1", $"{sportsEditionKey} must have uncapped CRM.MaxOpportunities (-1)");

        // Assert: Activities enabled
        featuresByName.Should().ContainKey("CRM.Activities.Enabled");
        featuresByName["CRM.Activities.Enabled"]
            .Should()
            .Be("true", $"{sportsEditionKey} must have CRM.Activities.Enabled set to true");

        // Assert: Tier-specific pipeline and manager grant rules
        if (sportsEditionKey is "SportsUltra" or "SportsEnterprise")
        {
            featuresByName["CRM.MaxPipelines"]
                .Should()
                .Be("-1", $"{sportsEditionKey} must have unlimited commercial pipelines (-1)");
            featuresByName["CRM.Pipelines.Custom"]
                .Should()
                .Be("true", $"{sportsEditionKey} must allow custom pipelines");
            featuresByName["CRM.ManagerGrants.Enabled"]
                .Should()
                .Be("true", $"{sportsEditionKey} must allow manager delegation grants");
        }
        else
        {
            featuresByName["CRM.MaxPipelines"]
                .Should()
                .Be("1", $"{sportsEditionKey} must have 1 default pipeline");
            featuresByName["CRM.Pipelines.Custom"]
                .Should()
                .Be("false", $"{sportsEditionKey} does not allow custom pipelines");
            featuresByName["CRM.ManagerGrants.Enabled"]
                .Should()
                .Be("false", $"{sportsEditionKey} does not allow manager delegation grants");
        }
    }

    [Theory]
    [InlineData("enterprise-core", false)]
    [InlineData("enterprise-commerce", true)]
    public void NeutralEnterpriseEditions_MustEnableHorizontalOperationsWithoutSportsOrVenue(
        string editionKey,
        bool expectCommerceAndFinance
    )
    {
        var definedFeatures = GetAllDefinedFeatures();
        var dummyFeatureLookup = BuildDummyFeatureLookup(definedFeatures);

        var features = editionKey switch
        {
            "enterprise-core" => EditionSeeder.GetEnterpriseCoreFeatureValues(dummyFeatureLookup),
            "enterprise-commerce" => EditionSeeder.GetEnterpriseCommerceFeatureValues(
                dummyFeatureLookup
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(editionKey)),
        };

        foreach (var ef in features)
        {
            ef.Feature = dummyFeatureLookup.Values.First(f => f.Id == ef.FeatureId);
        }

        var map = features.ToDictionary(f => f.Feature.Name, f => f.Value);

        // Horizontal foundations + CRM remain fully active
        map["Identity.Admins.Enabled"].Should().Be("true");
        map["OrganizationCore.Enabled"].Should().Be("true");
        map["PartyKernel.Enabled"].Should().Be("true");
        map["Hrms.Enabled"].Should().Be("true");
        map["WorkManagement.Enabled"].Should().Be("true");
        map["CustomFields.Enabled"].Should().Be("true");
        map["Compliance.Enabled"].Should().Be("true");
        map["Analytics.Enabled"].Should().Be("true");
        map["DataTransfer.Access"].Should().Be("true");
        map["CRM.Enabled"].Should().Be("true");

        // Sports & Venue remain strictly disabled
        map["Venue.Enabled"].Should().Be("false");
        map["Venue.GuestExperience.Enabled"].Should().Be("false");
        map["Academy.Enabled"].Should().Be("false");
        map["SportsCore.Enabled"].Should().Be("false");
        map["FootballIntelligence.Enabled"].Should().Be("false");

        var expectedCommerce = expectCommerceAndFinance ? "true" : "false";
        map["CatalogPricing.Enabled"].Should().Be(expectedCommerce);
        map["CatalogPricing.DynamicRules.Enabled"].Should().Be(expectedCommerce);
        map["CatalogPricing.TaxesDiscounts.Enabled"].Should().Be(expectedCommerce);
        map["Finance.Enabled"].Should().Be(expectedCommerce);
        map["Finance.OnlineGateways.Enabled"].Should().Be(expectedCommerce);
    }

    [Fact]
    public void AllModuleMenuProviderResources_MustCorrespondToDeclaredPermissions()
    {
        // 1. Collect all declared permissions across all IModulePermissionProvider implementations
        var permissionProviderTypes = ProviderAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModulePermissionProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .ToList();

        var declaredPermissions = new List<PermissionDefinition>();
        foreach (var type in permissionProviderTypes)
        {
            var provider = (IModulePermissionProvider)Activator.CreateInstance(type)!;
            declaredPermissions.AddRange(provider.GetPermissions());
        }

        var validPermissionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in declaredPermissions)
        {
            validPermissionKeys.Add($"{p.Resource}.{p.Action}");
            validPermissionKeys.Add(p.Resource);
            validPermissionKeys.Add($"{p.Resource}.view");
            validPermissionKeys.Add($"{p.Resource}.read");
        }

        // 2. Collect all IModuleMenuProvider implementations
        var menuProviderTypes = ProviderAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModuleMenuProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .ToList();

        var allMenuItems = new List<(string ProviderName, MenuItemDefinition Item)>();
        foreach (var type in menuProviderTypes)
        {
            var provider = (IModuleMenuProvider)Activator.CreateInstance(type)!;
            CollectMenuItems(type.Name, provider.GetMenuItems(), allMenuItems);
        }

        allMenuItems
            .Should()
            .NotBeEmpty("there should be menu items declared across module menu providers.");

        // 3. Verify each menu item's Resource against valid declared permissions
        var errors = new List<string>();
        foreach (var (providerName, item) in allMenuItems)
        {
            if (string.IsNullOrWhiteSpace(item.Resource))
                continue;

            var alternatives = item.Resource.Split(
                '|',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            foreach (var alt in alternatives)
            {
                var tokens = alt.Split(
                    ['&', '+'],
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
                foreach (var token in tokens)
                {
                    var isValid =
                        validPermissionKeys.Contains(token)
                        || validPermissionKeys.Contains($"{token}.view")
                        || validPermissionKeys.Contains($"{token}.read")
                        || validPermissionKeys.Contains($"{token}s")
                        || validPermissionKeys.Contains($"{token}s.view")
                        || validPermissionKeys.Contains($"{token}s.read");

                    if (!isValid)
                    {
                        errors.Add(
                            $"Menu item '{item.Slug}' in provider '{providerName}' defines Resource token '{token}' (from '{item.Resource}') which does not correspond to any declared permission."
                        );
                    }
                }
            }
        }

        errors
            .Should()
            .BeEmpty(
                "every Resource defined in IModuleMenuProvider must correspond to valid permissions declared in IModulePermissionProvider."
            );
    }

    private static void CollectMenuItems(
        string providerName,
        IEnumerable<MenuItemDefinition> items,
        List<(string ProviderName, MenuItemDefinition Item)> result
    )
    {
        foreach (var item in items)
        {
            result.Add((providerName, item));
            if (item.Children != null && item.Children.Count > 0)
            {
                CollectMenuItems(providerName, item.Children, result);
            }
        }
    }
}
