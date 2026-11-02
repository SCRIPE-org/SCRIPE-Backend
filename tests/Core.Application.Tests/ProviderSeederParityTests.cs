using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Seeding;
using AwesomeAssertions;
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
    };

    [Fact]
    public void AllDefinedFeatures_MustBePresentInEveryBaseEditionFeatureMatrixExactlyOnce()
    {
        // Arrange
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

        var definedFeatureKeys = definedFeatures.Select(f => f.Key).ToHashSet();
        definedFeatureKeys.Should().NotBeEmpty("there should be defined features in the modules.");

        // Construct a dummy Dictionary<string, Feature> to pass to the seeder's Get*FeatureValues helpers
        var dummyFeatureLookup = definedFeatures.ToDictionary(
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

        // Fetch each matrix from EditionSeeder static helper methods
        var matrices = new Dictionary<string, List<EditionFeature>>
        {
            ["Free"] = EditionSeeder.GetFreeFeatureValues(dummyFeatureLookup),
            ["Standard"] = EditionSeeder.GetStandardFeatureValues(dummyFeatureLookup),
            ["Enterprise"] = EditionSeeder.GetEnterpriseFeatureValues(dummyFeatureLookup),
            ["ErpFree"] = EditionSeeder.GetErpFreeFeatureValues(dummyFeatureLookup),
            ["ErpStandard"] = EditionSeeder.GetErpStandardFeatureValues(dummyFeatureLookup),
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
}
