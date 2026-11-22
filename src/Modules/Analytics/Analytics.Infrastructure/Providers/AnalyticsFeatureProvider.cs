using Core.Application.Abstractions.Seeding;

namespace Analytics.Infrastructure.Providers;

/// <summary>
/// Analytics module feature provider.
/// </summary>
public sealed class AnalyticsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Analytics";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Analytics.Access",
                "Analytics Module Access",
                "الوصول لوحدة التحليلات",
                "Enable Analytics module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                1300
            ),
            new(
                "Analytics.Enabled",
                "Analytics Module Enabled",
                "تفعيل وحدة التحليلات",
                "Enable all Analytics functions",
                null,
                "Boolean",
                "false",
                "Modules",
                1301
            ),
            new(
                "Analytics.Dashboards.MaxPerTenant",
                "Max Dashboards",
                "الحد الأقصى للوحات المعلومات",
                "Maximum custom dashboards per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1302
            ),
        ];
}
