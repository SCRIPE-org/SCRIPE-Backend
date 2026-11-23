using Core.Application.Abstractions.Seeding;

namespace Integrations.Infrastructure.Providers;

/// <summary>
/// Integrations module permission provider.
///
/// Owns all CRUD permissions for Integrations and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: integrations
/// </summary>
public sealed class IntegrationsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Integrations";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Integration Management ──
            new(
                Resource: "integrations",
                Action: "view",
                DescriptionEn: "View the list of integrations and their basic information.",
                DescriptionAr: "عرض قائمة Integrations ومعلوماتهم الأساسية.",
                NameEn: "View Integrations",
                NameAr: "عرض Integrations",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Enabled"
            ),
            new(
                Resource: "integrations",
                Action: "create",
                DescriptionEn: "Create new integration records.",
                DescriptionAr: "إنشاء سجلات Integration جديدة.",
                NameEn: "Create Integration",
                NameAr: "إنشاء Integration",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Enabled"
            ),
            new(
                Resource: "integrations",
                Action: "update",
                DescriptionEn: "Modify existing integration details.",
                DescriptionAr: "تعديل تفاصيل Integration الحالي.",
                NameEn: "Update Integration",
                NameAr: "تعديل Integration",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Enabled"
            ),
            new(
                Resource: "integrations",
                Action: "delete",
                DescriptionEn: "Delete a integration record (soft delete).",
                DescriptionAr: "حذف سجل Integration (حذف مؤقت).",
                NameEn: "Delete Integration",
                NameAr: "حذف Integration",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Enabled"
            ),
            // ── API Keys Management ──
            new(
                Resource: "apikeys",
                Action: "view",
                DescriptionEn: "View tenant API keys.",
                DescriptionAr: "عرض مفاتيح API الخاصة بالمستأجر.",
                NameEn: "View API Keys",
                NameAr: "عرض مفاتيح واجهة برمجة التطبيقات",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.ApiKeys.Enabled"
            ),
            new(
                Resource: "apikeys",
                Action: "create",
                DescriptionEn: "Create new API keys.",
                DescriptionAr: "إنشاء مفاتيح API جديدة.",
                NameEn: "Create API Key",
                NameAr: "إنشاء مفتاح واجهة برمجة التطبيقات",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.ApiKeys.Enabled"
            ),
            new(
                Resource: "apikeys",
                Action: "delete",
                DescriptionEn: "Revoke API keys.",
                DescriptionAr: "إلغاء تنشيط مفاتيح API.",
                NameEn: "Revoke API Key",
                NameAr: "إلغاء تنشيط مفتاح واجهة برمجة التطبيقات",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.ApiKeys.Enabled"
            ),
            new(
                Resource: "apikeys",
                Action: "update",
                DescriptionEn: "Update API key settings and rotate secrets.",
                DescriptionAr: "تحديث إعدادات وتدوير أسرار مفتاح API.",
                NameEn: "Update API Key",
                NameAr: "تحديث مفتاح واجهة برمجة التطبيقات",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.ApiKeys.Enabled"
            ),
            // ── Webhooks Management ──
            new(
                Resource: "webhooks",
                Action: "view",
                DescriptionEn: "View webhook subscriptions and delivery logs.",
                DescriptionAr: "عرض اشتراكات الويب هوك وسجلات التسليم.",
                NameEn: "View Webhooks",
                NameAr: "عرض الويب هوك",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Webhooks.Enabled"
            ),
            new(
                Resource: "webhooks",
                Action: "create",
                DescriptionEn: "Create new webhook subscriptions.",
                DescriptionAr: "إنشاء اشتراكات ويب هوك جديدة.",
                NameEn: "Create Webhook",
                NameAr: "إنشاء ويب هوك",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Webhooks.Enabled"
            ),
            new(
                Resource: "webhooks",
                Action: "update",
                DescriptionEn: "Modify webhook subscriptions.",
                DescriptionAr: "تعديل اشتراكات الويب هوك.",
                NameEn: "Update Webhook",
                NameAr: "تعديل ويب هوك",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Webhooks.Enabled"
            ),
            new(
                Resource: "webhooks",
                Action: "delete",
                DescriptionEn: "Delete webhook subscriptions.",
                DescriptionAr: "حذف اشتراكات الويب هوك.",
                NameEn: "Delete Webhook",
                NameAr: "حذف ويب هوك",
                Category: "Integrations Management",
                RequiredModule: "Integrations",
                RequiredFeature: "Integrations.Webhooks.Enabled"
            ),
        }.AsReadOnly();
}
