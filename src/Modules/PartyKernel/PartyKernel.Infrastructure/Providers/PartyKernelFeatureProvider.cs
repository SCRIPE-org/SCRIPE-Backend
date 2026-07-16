using Core.Application.Abstractions.Seeding;

namespace PartyKernel.Infrastructure.Providers;

/// <summary>
/// PartyKernel module feature provider.
/// </summary>
public sealed class PartyKernelFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "PartyKernel";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("PartyKernel.Access", "PartyKernel Module Access", "الوصول لوحدة النواة الأساسية للأطراف",
            "Enable PartyKernel module access for tenant", null, "Boolean", "false", "Modules", 1200),

        new("PartyKernel.Enabled", "PartyKernel Module Enabled", "تفعيل وحدة النواة الأساسية للأطراف",
            "Enable all PartyKernel functions", null, "Boolean", "false", "Modules", 1201),
    ];
}
