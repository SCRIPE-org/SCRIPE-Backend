using Core.Application.Abstractions.Seeding;

namespace WorkManagement.Infrastructure.Providers;

/// <summary>
/// WorkManagement module feature provider.
/// </summary>
public sealed class WorkManagementFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "WorkManagement";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "WorkManagement.Access",
                "WorkManagement Module Access",
                "الوصول لوحدة إدارة العمل",
                "Enable WorkManagement module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                900
            ),
            new(
                "WorkManagement.Enabled",
                "WorkManagement Module Enabled",
                "تفعيل وحدة إدارة العمل",
                "Enable all WorkManagement functions",
                null,
                "Boolean",
                "false",
                "Modules",
                901
            ),
            new(
                "WorkManagement.Tasks.MaxPerTenant",
                "Max Tasks",
                "الحد الأقصى للمهام",
                "Maximum active tasks/notes per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                902
            ),
        ];
}
