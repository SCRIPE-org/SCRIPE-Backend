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
        new("Analytics.Access", "Analytics Module Access", "الوصول لوحدة التحليلات",
            "Enable Analytics module access for tenant", null, "Boolean", "false", "Modules", 1300),

        new("Analytics.Enabled", "Analytics Module Enabled", "تفعيل وحدة التحليلات",
            "Enable all Analytics functions", null, "Boolean", "false", "Modules", 1301),
    ];
}
