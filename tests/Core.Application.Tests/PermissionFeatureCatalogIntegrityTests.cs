using System.Reflection;
using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Services;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// Verifies catalog integrity across all 19 backend module permission and feature providers:
/// zero duplicate keys, 100% valid Boolean feature references, explicit feature ownership
/// (zero ambiguous null gates), <see cref="PermissionCatalogCache"/> evaluation semantics, and
/// complete classification parity for permissions not referenced by a literal string in runtime code.
/// </summary>
public sealed partial class PermissionFeatureCatalogIntegrityTests
{
    private static readonly IReadOnlyList<Assembly> ProviderAssemblies =
    [
        typeof(Analytics.Infrastructure.Providers.AnalyticsFeatureProvider).Assembly,
        typeof(CatalogPricing.Infrastructure.Providers.CatalogPricingFeatureProvider).Assembly,
        typeof(Communication.Infrastructure.Providers.CommunicationFeatureProvider).Assembly,
        typeof(Compliance.Infrastructure.Providers.ComplianceFeatureProvider).Assembly,
        typeof(CRM.Infrastructure.Providers.CRMFeatureProvider).Assembly,
        typeof(CustomFields.Infrastructure.Providers.CustomFieldsFeatureProvider).Assembly,
        typeof(DataTransfer.Infrastructure.Providers.DataTransferFeatureProvider).Assembly,
        typeof(Entitlements.Infrastructure.Providers.EntitlementsFeatureProvider).Assembly,
        typeof(Finance.Infrastructure.Providers.FinanceFeatureProvider).Assembly,
        typeof(Hrms.Infrastructure.Providers.HrmsFeatureProvider).Assembly,
        typeof(Identity.Infrastructure.Providers.IdentityFeatureProvider).Assembly,
        typeof(Integrations.Infrastructure.Providers.IntegrationsFeatureProvider).Assembly,
        typeof(Marketplace.Infrastructure.Providers.MarketplaceFeatureProvider).Assembly,
        typeof(Media.Infrastructure.Providers.MediaFeatureProvider).Assembly,
        typeof(OrganizationCore.Infrastructure.Providers.OrganizationCoreFeatureProvider).Assembly,
        typeof(PartyKernel.Infrastructure.Providers.PartyKernelFeatureProvider).Assembly,
        typeof(Plugins.Infrastructure.Providers.PluginsFeatureProvider).Assembly,
        typeof(Venue.Infrastructure.Providers.VenueFeatureProvider).Assembly,
        typeof(WorkManagement.Infrastructure.Providers.WorkManagementFeatureProvider).Assembly,
        typeof(Academy.Infrastructure.DependencyInjection).Assembly,
        typeof(SportsCore.Infrastructure.DependencyInjection).Assembly,
    ];

    /// <summary>
    /// Explicitly allowlisted permissions that intentionally carry no feature flag toggle
    /// because they are globally available within their declared scope
    /// (tenant-eligible self-service operations or unflagged <c>PlatformOnly</c> system operations).
    /// </summary>
    private static readonly HashSet<string> ExplicitlyGloballyAvailablePermissions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        // Tenant self-service & actor workspace context
        "tenants.view_self",
        "profile.view",
        "profile.update",
        "identity_context.switch",
        "identity_context.scopes_view",
        "identity_context.scopes_manage",
        "identity_context.devices_manage",
        // Unflagged PlatformOnly system operations
        "system.security.manage",
        "signup_content.view",
        "signup_content.manage",
    };

    private enum UnreferencedPermissionCategory
    {
        PolymorphicEntityBridge,
        MenuResourceConvention,
        UnimplementedOrDeferredApiSurface,
        DataExchangeOrReservedActionVariant,
        ConsolidatedIntoSiblingPermission,
        SelfServiceAdminOnlyEndpoint,
    }

    private static readonly Dictionary<string, UnreferencedPermissionCategory>
        ExpectedUnreferencedClassification = new(StringComparer.OrdinalIgnoreCase)
        {
            // Polymorphic EntityTypeRegistry / CustomFields (.update/.view) & Media upload bridges
            ["compliance_dsr.update"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["compliance_retention.update"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["compliance_data_inventory.update"] =
                UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["tenant_payment_gateways.update"] =
                UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["appreviews.update"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["plugins_installed.update"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["reservations.update"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["availability-exceptions.update"] =
                UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["crm.accounts.view"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["crm.contacts.view"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["crm.opportunities.view"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,
            ["crm.activities.view"] = UnreferencedPermissionCategory.PolymorphicEntityBridge,

            // MenuPermissionEvaluator resolves "{MenuItem.Resource}.view" dynamically
            ["themes.view"] = UnreferencedPermissionCategory.MenuResourceConvention,
            ["analytics.view"] = UnreferencedPermissionCategory.MenuResourceConvention,
            ["venue-reports.view"] = UnreferencedPermissionCategory.MenuResourceConvention,

            // Declared ahead of controllers or inside DI-disabled modules (Plugins)
            ["catalog-pricing.set-price-rule.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["catalog-pricing.apply-contract-rate.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["catalog-pricing.validate-eligibility.view"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["catalog-pricing.snapshot-price.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["catalog-pricing.retire-offering.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["bundles.view"] = UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["bundles.view_details"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["bundles.create"] = UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["bundles.update"] = UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["bundles.delete"] = UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["plugins_installed.configure"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["plugins_data_store.view"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["plugins_data_store.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["menus.manage_links"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,
            ["sports-core.sports.manage"] =
                UnreferencedPermissionCategory.UnimplementedOrDeferredApiSurface,

            // Granular DataExchange or reserved action variants not mapped to active controller routes
            ["parties.audit"] = UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["parties.import"] = UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["parties.export"] = UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["invoices.export"] = UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["commissions.export"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["user_subscriptions.delete"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["stripe_connect.delete"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["audit.view_children"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["audit.export_pdf"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["analytics.view_children"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,
            ["analytics.export"] =
                UnreferencedPermissionCategory.DataExchangeOrReservedActionVariant,

            // Consolidated in controllers onto a sibling permission (e.g. admins.view / roles.create / tenants.update)
            ["features.resolve"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["admins.view_details"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["admins.bulk_activate"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["admins.bulk_deactivate"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["admins.bulk_delete"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["roles.clone"] = UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["tenants.manage_quotas"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["tenants.manage_settings"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["security.manage_settings"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["system.impersonate"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["system.manage_settings"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["users.reset_password"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["users.impersonate"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,
            ["users.assign_group"] =
                UnreferencedPermissionCategory.ConsolidatedIntoSiblingPermission,

            // Self-service Account endpoints guarded by authenticated [AdminOnly] ownership checks
            ["profile.view"] = UnreferencedPermissionCategory.SelfServiceAdminOnlyEndpoint,
            ["profile.update"] = UnreferencedPermissionCategory.SelfServiceAdminOnlyEndpoint,
        };

    [GeneratedRegex(@"""([^""\r\n]+)""", RegexOptions.Compiled)]
    private static partial Regex QuotedStringLiteralRegex();

    private static IReadOnlyList<IModulePermissionProvider> CreateAllPermissionProviders() =>
        ProviderAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModulePermissionProvider).IsAssignableFrom(t)
                && t.IsClass
                && !t.IsAbstract
            )
            .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
            .ToList();

    private static IReadOnlyList<FeatureDefinition> GetAllFeatureDefinitions() =>
        ProviderAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModuleFeatureProvider).IsAssignableFrom(t)
                && t.IsClass
                && !t.IsAbstract
            )
            .Select(t => (IModuleFeatureProvider)Activator.CreateInstance(t)!)
            .SelectMany(p => p.GetFeatures())
            .ToList();

    private static string FindBackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx")))
            dir = dir.Parent;

        return dir?.FullName
            ?? throw new InvalidOperationException(
                "Could not locate SCRIPE-Backend root containing SCRIPE-Backend.slnx."
            );
    }

    [Fact]
    public void FeatureAndPermissionCatalogs_ShouldHaveZeroDuplicateKeysAcrossAll19Modules()
    {
        var features = GetAllFeatureDefinitions();
        var featureKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicateFeatures = features
            .Where(f => !featureKeys.Add(f.Key))
            .Select(f => f.Key)
            .ToList();

        duplicateFeatures
            .Should()
            .BeEmpty("every declared FeatureDefinition.Key across all modules must be unique.");

        var providers = CreateAllPermissionProviders();
        var cache = new PermissionCatalogCache(providers);

        features.Count.Should().BeGreaterThanOrEqualTo(190);
        cache.GetAll().Count.Should().BeGreaterThanOrEqualTo(490);
    }

    [Fact]
    public void AllPermissionDefinitions_MustHaveExplicitValidFeatureOwnership()
    {
        var featuresByKey = GetAllFeatureDefinitions()
            .ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);
        var providers = CreateAllPermissionProviders();
        var cache = new PermissionCatalogCache(providers);

        var failures = new List<string>();

        foreach (var permission in cache.GetAll())
        {
            var effectiveFeatures = permission.GetEffectiveRequiredFeatures();

            if (!permission.HasExplicitFeatureOwnership)
            {
                failures.Add(
                    $"Permission '{permission.Code}' ({permission.RequiredModule}) has neither RequiredFeature/RequiredAnyFeatures nor IsGloballyAvailable."
                );
                continue;
            }

            if (permission.IsGloballyAvailable && effectiveFeatures.Count > 0)
            {
                failures.Add(
                    $"Permission '{permission.Code}' mixes IsGloballyAvailable=true with required features [{string.Join(", ", effectiveFeatures)}]."
                );
            }

            if (
                permission.IsGloballyAvailable
                && !ExplicitlyGloballyAvailablePermissions.Contains(permission.Code)
            )
            {
                failures.Add(
                    $"Permission '{permission.Code}' declares IsGloballyAvailable=true without being in the allowlisted global permission set."
                );
            }

            if (
                permission.RequiredAnyFeatures is { Count: > 0 }
                && (
                    string.IsNullOrWhiteSpace(permission.RequiredFeature)
                    || !permission.RequiredAnyFeatures.Contains(
                        permission.RequiredFeature,
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
            {
                failures.Add(
                    $"Permission '{permission.Code}' uses RequiredAnyFeatures without setting RequiredFeature to one of its entries."
                );
            }

            foreach (var featureKey in effectiveFeatures)
            {
                if (!featuresByKey.TryGetValue(featureKey, out var feature))
                {
                    failures.Add(
                        $"Permission '{permission.Code}' references unknown feature '{featureKey}'."
                    );
                    continue;
                }

                if (!feature.ValueType.Equals("Boolean", StringComparison.OrdinalIgnoreCase))
                {
                    failures.Add(
                        $"Permission '{permission.Code}' references non-Boolean feature '{featureKey}' ({feature.ValueType})."
                    );
                }
            }
        }

        failures
            .Should()
            .BeEmpty(
                "every module permission must map to valid Boolean feature key(s) or explicitly allowlisted global scope."
            );
    }

    [Fact]
    public void PermissionCatalogCache_ShouldEvaluateSingleMultiGlobalAndUnknownPermissionsCorrectly()
    {
        var cache = new PermissionCatalogCache(CreateAllPermissionProviders());

        // Globally available self-service & platform permissions pass even with empty tenant features
        cache
            .IsFeatureSatisfied("tenants.view_self", new Dictionary<string, string>())
            .Should()
            .BeTrue();
        cache
            .IsFeatureSatisfied("profile.view", new Dictionary<string, string>())
            .Should()
            .BeTrue();
        cache
            .IsFeatureSatisfied("identity_context.switch", new Dictionary<string, string>())
            .Should()
            .BeTrue();
        cache.IsPlatformOnly("system.security.manage").Should().BeTrue();
        cache.IsGloballyAvailable("system.security.manage").Should().BeTrue();

        // Unknown permissions fail closed
        cache
            .IsFeatureSatisfied(
                "nonexistent.permission",
                new Dictionary<string, string> { ["CRM.Enabled"] = "true" }
            )
            .Should()
            .BeFalse();

        // Single feature check respects true/false values
        cache
            .IsFeatureSatisfied(
                "crm.leads.read",
                new Dictionary<string, string> { ["CRM.Enabled"] = "false" }
            )
            .Should()
            .BeFalse();
        cache
            .IsFeatureSatisfied(
                "crm.leads.read",
                new Dictionary<string, string> { ["CRM.Enabled"] = "true" }
            )
            .Should()
            .BeTrue();

        // Multi-feature OR semantics (Marketplace vendor submission vs platform admin review)
        cache
            .IsFeatureSatisfied(
                "appsubmissions.create",
                new Dictionary<string, string>
                {
                    ["Marketplace.Enabled"] = "false",
                    ["Marketplace.SubmitApps"] = "true",
                }
            )
            .Should()
            .BeTrue();
        cache
            .IsFeatureSatisfied(
                "appsubmissions.create",
                new Dictionary<string, string>
                {
                    ["Marketplace.Enabled"] = "false",
                    ["Marketplace.SubmitApps"] = "false",
                }
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void LiteralUnreferencedPermissions_MustMatchAuditedClassificationCatalog()
    {
        var srcRoot = Path.Combine(FindBackendRoot(), "src");
        var providers = CreateAllPermissionProviders();
        var cache = new PermissionCatalogCache(providers);

        var referencedLiterals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var catalogCodes = cache.GetAll().Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (
            var csFile in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
        )
        {
            if (
                csFile.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || csFile.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                || csFile.Contains(
                    $"{Path.DirectorySeparatorChar}Providers{Path.DirectorySeparatorChar}"
                )
                || csFile.Contains(
                    $"{Path.DirectorySeparatorChar}Seeding{Path.DirectorySeparatorChar}"
                )
            )
            {
                continue;
            }

            var content = File.ReadAllText(csFile);
            foreach (Match match in QuotedStringLiteralRegex().Matches(content))
            {
                var literal = match.Groups[1].Value;
                if (catalogCodes.Contains(literal))
                    referencedLiterals.Add(literal);
            }
        }

        var unreferenced = catalogCodes
            .Where(code => !referencedLiterals.Contains(code))
            .OrderBy(code => code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var unexpectedUnreferenced = unreferenced
            .Where(code => !ExpectedUnreferencedClassification.ContainsKey(code))
            .ToList();
        var staleClassifications = ExpectedUnreferencedClassification
            .Keys.Where(code => !unreferenced.Contains(code, StringComparer.OrdinalIgnoreCase))
            .ToList();

        unexpectedUnreferenced
            .Should()
            .BeEmpty(
                "every permission without a direct literal reference in runtime src/ must be explicitly classified."
            );
        staleClassifications
            .Should()
            .BeEmpty(
                "classification entries for permissions that are now literally referenced in src/ should be removed to keep parity exact."
            );
    }
}
