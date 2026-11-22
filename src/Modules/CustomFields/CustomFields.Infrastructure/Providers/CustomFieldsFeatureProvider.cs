using Core.Application.Abstractions.Seeding;
using CustomFields.Application.Abstractions;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module feature provider.
/// </summary>
public sealed class CustomFieldsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "CustomFields";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "CustomFields.Access",
                "CustomFields Module Access",
                "الوصول لوحدة الحقول المخصصة",
                "Enable CustomFields module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                1000
            ),
            new(
                "CustomFields.Enabled",
                "CustomFields Module Enabled",
                "تفعيل وحدة الحقول المخصصة",
                "Enable all CustomFields functions",
                null,
                "Boolean",
                "false",
                "Modules",
                1001
            ),
            new(
                "CustomFields.Fields.MaxPerTenant",
                "Max Custom Fields",
                "الحد الأقصى للحقول المخصصة",
                "Maximum custom fields per entity context per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                1002
            ),
            new(
                CustomFieldsCutoverFlags.FlagNameFor("communication.message-template"),
                "CustomFields Read Cutover (Message Templates)",
                "تحويل قراءة الحقول المخصصة (قوالب الرسائل)",
                "Wave 1 Step 1.4 canary: serve message-template custom field values from the new EntityFieldValue table instead of CustomFieldValue. Defaults off.",
                null,
                "Boolean",
                "false",
                "Migration",
                1003
            ),
        ];
}
