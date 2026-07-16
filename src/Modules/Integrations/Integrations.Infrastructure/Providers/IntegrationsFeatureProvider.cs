using Core.Application.Abstractions.Seeding;

namespace Integrations.Infrastructure.Providers;

/// <summary>
/// Integrations module feature provider.
/// </summary>
public sealed class IntegrationsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Integrations";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Integrations.Access", "Integrations Module Access", "الوصول لوحدة التكاملات",
            "Enable Integrations module access for tenant", null, "Boolean", "false", "Modules", 700),

        new("Integrations.Enabled", "Integrations Module Enabled", "تفعيل وحدة التكاملات",
            "Enable all Integrations functions", null, "Boolean", "false", "Modules", 701),
    ];
}
