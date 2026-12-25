using Core.Application.Abstractions.Seeding;

namespace Contacts.Infrastructure.Providers;

/// <summary>
/// Contacts module feature provider.
/// </summary>
public sealed class ContactsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Contacts";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Contacts.Access",
                "Contacts Module Access",
                "الوصول لوحدة النواة الأساسية للأطراف",
                "Enable Contacts module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                1200
            ),
            new(
                "Contacts.Enabled",
                "Contacts Module Enabled",
                "تفعيل وحدة النواة الأساسية للأطراف",
                "Enable all Contacts functions",
                null,
                "Boolean",
                "false",
                "Modules",
                1201
            ),
            new(
                "Contacts.Contacts.MaxPerTenant",
                "Max Contact Profiles",
                "الحد الأقصى لملفات الأطراف",
                "Maximum person and organization party profiles per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1202
            ),
            new(
                "Contacts.DataImport",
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
