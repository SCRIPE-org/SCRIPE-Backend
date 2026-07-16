using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Hrms module feature provider.
/// </summary>
public sealed class HrmsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Hrms";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("Hrms.Access", "HRMS Module Access", "الوصول لوحدة إدارة الموظفين",
            "Enable HRMS module access for tenant", null, "Boolean", "false", "Modules", 800),

        new("Hrms.Enabled", "HRMS Module Enabled", "تفعيل وحدة إدارة الموظفين",
            "Enable all HRMS functions", null, "Boolean", "false", "Modules", 801),
    ];
}
