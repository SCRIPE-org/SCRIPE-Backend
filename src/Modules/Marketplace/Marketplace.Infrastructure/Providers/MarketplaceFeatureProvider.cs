using Core.Application.Abstractions.Seeding;

namespace Marketplace.Infrastructure.Providers;

/// <summary>
/// Marketplace module feature provider.
///
/// Declares the platform feature catalog that controls what marketplace capabilities
/// tenants can access.
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// </summary>
public sealed class MarketplaceFeatureProvider : IModuleFeatureProvider
{
    /// <summary>Gets the module name used for feature grouping and edition binding.</summary>
    public string ModuleName => "Marketplace";

    /// <summary>
    /// Returns the feature catalog for the Marketplace module.
    /// Features: Enabled (boolean), SubmitApps (boolean), Monetization (boolean),
    /// MaxListings (numeric, -1 = unlimited).
    /// </summary>
    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  MARKETPLACE MODULE
            // ═══════════════════════════════════════════════════════════════
            new(
                "Marketplace.Enabled",
                "Marketplace Module",
                "وحدة المتجر",
                "Enable marketplace access and app browsing",
                null,
                "Boolean",
                "false",
                "Modules",
                900
            ),
            new(
                "Marketplace.SubmitApps",
                "Submit Apps",
                "تقديم تطبيقات",
                "Allow users to register as developers and submit apps",
                null,
                "Boolean",
                "false",
                "Modules",
                901
            ),
            new(
                "Marketplace.Monetization",
                "Monetize Apps",
                "استثمار التطبيقات",
                "Allow developers to charge for their apps",
                null,
                "Boolean",
                "false",
                "Modules",
                902
            ),
            new(
                "Marketplace.MaxListings",
                "Maximum App Listings",
                "الحد الأقصى للتطبيقات",
                "Maximum number of apps a developer can list (-1 for unlimited)",
                null,
                "Numeric",
                "5",
                "Limits",
                903
            ),
            new(
                "Marketplace.Reviews",
                "App Reviews",
                "تقييمات التطبيقات",
                "Allow users to submit reviews and ratings for marketplace apps",
                null,
                "Boolean",
                "true",
                "Modules",
                904
            ),
            new(
                "Marketplace.CommissionRatePercent",
                "Marketplace Commission Rate Override",
                "نسبة عمولة السوق المخصصة",
                "Per-edition commission rate (0-100) taken from this developer's marketplace sales. -1 = no edition-level override, fall through to the platform default rate.",
                null,
                "Numeric",
                "-1",
                "Limits",
                905
            ),
        ];
}
