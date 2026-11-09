using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

/// <summary>
/// Plugins module feature provider.
///
/// Declares the platform feature catalog that controls what plugin capabilities
/// tenants can access.
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// </summary>
public sealed class PluginsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Plugins";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  PLUGINS MODULE
            // ═══════════════════════════════════════════════════════════════
            new(
                "Plugins.Enabled",
                "Plugins Module",
                "وحدة الإضافات",
                "Enable plugins management and execution",
                null,
                "Boolean",
                "false",
                "Modules",
                800
            ),
            new(
                "Plugins.MaxInstalled",
                "Maximum Installed Plugins",
                "الحد الأقصى للإضافات المثبتة",
                "Maximum active plugin installations per tenant (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Limits",
                801
            ),
            new(
                "Plugins.Tier1Access",
                "Tier 1 Plugins Access",
                "الوصول لإضافات المستوى 1",
                "Allow access to certified Tier 1 internal plugins",
                null,
                "Boolean",
                "false",
                "Security",
                802
            ),
            new(
                "Plugins.MarketplaceBrowse",
                "Marketplace Browse",
                "تصفح متجر الإضافات",
                "Allow browsing the plugin marketplace",
                null,
                "Boolean",
                "false",
                "Modules",
                803
            ),
            new(
                "Plugins.MarketplaceInstall",
                "Marketplace Install",
                "تثبيت إضافات المتجر",
                "Allow installing third-party plugins from the marketplace",
                null,
                "Boolean",
                "false",
                "Security",
                804
            ),
            new(
                "Plugins.CustomDevelop",
                "Custom Plugin Development",
                "تطوير إضافات مخصصة",
                "Allow developing and deploying custom private plugins",
                null,
                "Boolean",
                "false",
                "Security",
                805
            ),
            // F-09 fix: these two keys were already enforced via IFeatureChecker.GetLimitAsync
            // (PluginSandbox, SetPluginDataCommandHandler) but never declared here, so the
            // undeclared-key fallback silently granted every tenant unlimited (-1) access on
            // every edition. Marketplace/Plugins remain business-deferred — seeded at literal 0
            // (not a real production limit) in every base edition while Plugins.Enabled is false.
            new(
                "Plugins.MaxApiCallsPerMinute",
                "Max Plugin API Calls Per Minute",
                "الحد الأقصى لطلبات API للإضافة في الدقيقة",
                "Maximum Tier 2 plugin API calls per tenant per minute (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Limits",
                806
            ),
            new(
                "Plugins.DataStoreSizeBytes",
                "Plugin Data Store Size Limit",
                "الحد الأقصى لحجم مخزن بيانات الإضافة",
                "Maximum total plugin data store size per tenant in bytes (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Limits",
                807
            ),
        ];
}
