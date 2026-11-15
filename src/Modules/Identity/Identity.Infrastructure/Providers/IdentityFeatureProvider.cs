using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Identity module feature provider.
///
/// Declares all feature definitions that control what Identity and Tenancy
/// capabilities a tenant can access based on their subscription edition.
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Identity.Infrastructure DependencyInjection.cs.
///
/// Features are organized by Module → Category → SortOrder:
///   Modules:    Identity, Tenancy
///   Categories: Modules, Quotas, Security, Configuration
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    /// <summary>
    /// Gets the owning module name for this feature provider.
    /// </summary>
    public string ModuleName => "Identity";

    /// <summary>
    /// Returns all feature flag and quota definitions for the Identity and Tenancy modules.
    /// </summary>
    /// <returns>A read-only list of feature definitions.</returns>
    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            .. GetCoreFeatures(),
            .. GetSecurityFeatures(),
            .. GetPlatformOpsFeatures(),
            .. GetDashboardBuilderFeatures(),
            .. GetTenancyFeatures(),
        ];
}
