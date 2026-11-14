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
            new(
                "PartyKernel.Access",
                "PartyKernel Module Access",
                "الوصول لوحدة النواة الأساسية للأطراف",
                "Enable PartyKernel module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                1200
            ),
            new(
                "PartyKernel.Enabled",
                "PartyKernel Module Enabled",
                "تفعيل وحدة النواة الأساسية للأطراف",
                "Enable all PartyKernel functions",
                null,
                "Boolean",
                "false",
                "Modules",
                1201
            ),
            new(
                "PartyKernel.Parties.MaxPerTenant",
                "Max Party Profiles",
                "الحد الأقصى لملفات الأطراف",
                "Maximum person and organization party profiles per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1202
            ),
            new(
                "PartyKernel.DataImport",
                "Contacts Directory Bulk Import",
                "الاستيراد الجماعي لدليل جهات الاتصال",
                "Enable schema-aware bulk import of person, organization, and contact method records.",
                "تفعيل الاستيراد الجماعي لملفات الأفراد والمؤسسات ووسائل الاتصال.",
                "Boolean",
                "false",
                "Modules",
                1203
            ),
        ];
}
