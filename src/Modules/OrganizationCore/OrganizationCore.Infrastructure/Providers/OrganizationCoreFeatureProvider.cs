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
            new(
                "OrganizationCore.Access",
                "OrganizationCore Module Access",
                "الوصول لوحدة هيكل المؤسسة",
                "Enable OrganizationCore module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                1100
            ),
            new(
                "OrganizationCore.Enabled",
                "OrganizationCore Module Enabled",
                "تفعيل وحدة هيكل المؤسسة",
                "Enable all OrganizationCore functions",
                null,
                "Boolean",
                "false",
                "Modules",
                1101
            ),
            new(
                "OrganizationCore.Branches.MaxPerTenant",
                "Max Branches",
                "الحد الأقصى للفروع",
                "Maximum branches per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1102
            ),
            new(
                "OrganizationCore.Departments.MaxPerTenant",
                "Max Departments",
                "الحد الأقصى للأقسام",
                "Maximum departments per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1103
            ),
            new(
                "OrganizationCore.Teams.MaxPerTenant",
                "Max Teams",
                "الحد الأقصى للفرق",
                "Maximum teams per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1104
            ),
        ];
}
