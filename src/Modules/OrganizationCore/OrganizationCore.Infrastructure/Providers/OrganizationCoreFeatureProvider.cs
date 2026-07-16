using Core.Application.Abstractions.Seeding;

namespace OrganizationCore.Infrastructure.Providers;

/// <summary>
/// OrganizationCore module feature provider.
/// </summary>
public sealed class OrganizationCoreFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "OrganizationCore";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("OrganizationCore.Access", "OrganizationCore Module Access", "الوصول لوحدة هيكل المؤسسة",
            "Enable OrganizationCore module access for tenant", null, "Boolean", "false", "Modules", 1100),

        new("OrganizationCore.Enabled", "OrganizationCore Module Enabled", "تفعيل وحدة هيكل المؤسسة",
            "Enable all OrganizationCore functions", null, "Boolean", "false", "Modules", 1101),
    ];
}
