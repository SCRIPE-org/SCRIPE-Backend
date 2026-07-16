using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module feature provider.
/// </summary>
public sealed class CustomFieldsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "CustomFields";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        new("CustomFields.Access", "CustomFields Module Access", "الوصول لوحدة الحقول المخصصة",
            "Enable CustomFields module access for tenant", null, "Boolean", "false", "Modules", 1000),

        new("CustomFields.Enabled", "CustomFields Module Enabled", "تفعيل وحدة الحقول المخصصة",
            "Enable all CustomFields functions", null, "Boolean", "false", "Modules", 1001),
    ];
}
