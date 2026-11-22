using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;

namespace CatalogPricing.Infrastructure.Providers;

/// <summary>
/// Sovereign feature definition provider for the CatalogPricing module.
/// Automatically collected by FeatureSeeder on application startup.
/// </summary>
public sealed class CatalogPricingFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "CatalogPricing";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "CatalogPricing.Enabled",
                "Catalog & Pricing Engine",
                "محرك الكتالوج والتسعير",
                "Master license enabling catalog items, price books, and dynamic booking quotes.",
                "الترخيص الأساسي لتشغيل عناصر الكتالوج ودفاتر الأسعار وعروض الأسعار الديناميكية.",
                "Boolean",
                "false",
                "Catalog & Pricing",
                10
            ),
            new(
                "CatalogPricing.DynamicRules.Enabled",
                "Dynamic Pricing Rules",
                "قواعد التسعير الديناميكية",
                "Enables condition-based pricing rules and peak-hour multipliers.",
                "تفعيل قواعد التسعير الشرطية ومضاعفات أوقات الذروة.",
                "Boolean",
                "false",
                "Catalog & Pricing",
                20
            ),
            new(
                "CatalogPricing.TaxesDiscounts.Enabled",
                "Taxes & Discounts Engine",
                "محرك الضرائب والخصومات",
                "Enables tax category management and commercial discount calculation rules.",
                "تفعيل إدارة الفئات الضريبية وقواعد حساب الخصومات التجارية.",
                "Boolean",
                "false",
                "Catalog & Pricing",
                30
            ),
        ];
}
