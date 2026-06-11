
using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Platform-core feature provider.
///
/// Declares feature definitions for cross-cutting platform capabilities
/// that do not yet have a dedicated backend module:
///   - Communication.*  — email templates, manual/bulk emails, webhooks
///   - Media.*          — file upload, storage quotas, image processing
///
/// ⚠ Modules that already have dedicated Infrastructure projects own their features:
///   Plugins.*      → PluginsFeatureProvider     (Plugins.Infrastructure)
///   Marketplace.*  → MarketplaceFeatureProvider  (Marketplace.Infrastructure)
///   Compliance.*   → ComplianceFeatureProvider   (Compliance.Infrastructure)
///
/// When Communication or Media gain their own Infrastructure projects,
/// migrate these entries there and remove them from here.
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Entitlements.Infrastructure DependencyInjection.cs.
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed class PlatformCoreFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "PlatformCore";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        // ═══════════════════════════════════════════════════════════════
        //  COMMUNICATION MODULE  (no dedicated Infrastructure project yet)
        // ═══════════════════════════════════════════════════════════════
        new("Communication.Enabled", "Communication Module", "وحدة الاتصالات",
            "Enable communication module (emails, templates, webhooks)", null, "Boolean", "false", "Modules", 500),

        new("Communication.EmailTemplates.Enabled", "Email Templates", "قوالب البريد الإلكتروني",
            "Enable custom email/message template management", null, "Boolean", "false", "Modules", 501),

        new("Communication.EmailTemplates.MaxPerTenant", "Max Templates", "الحد الأقصى للقوالب",
            "Maximum email templates per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 502),

        new("Communication.ManualEmails.Enabled", "Manual Emails", "إرسال البريد اليدوي",
            "Allow sending manual emails to users/admins", null, "Boolean", "false", "Modules", 503),

        new("Communication.ManualEmails.MaxPerDay", "Max Emails/Day", "الحد الأقصى للبريد يومياً",
            "Maximum manual emails per day per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 504),

        new("Communication.BulkEmails.Enabled", "Bulk Emails", "البريد الجماعي",
            "Allow sending bulk emails to multiple recipients at once", null, "Boolean", "false", "Modules", 505),

        new("Communication.Notifications.Enabled", "Send Notifications", "إرسال الإشعارات",
            "Enable sending notifications from communication module", null, "Boolean", "false", "Modules", 506),

        new("Communication.Webhooks.Enabled", "Webhooks", "خطافات الويب",
            "Enable webhook subscription management", null, "Boolean", "false", "Modules", 510),

        new("Communication.Webhooks.MaxPerTenant", "Max Webhooks", "الحد الأقصى للخطافات",
            "Maximum webhook subscriptions per tenant (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 511),

        // ═══════════════════════════════════════════════════════════════
        //  MEDIA MODULE  (no dedicated Infrastructure project yet)
        // ═══════════════════════════════════════════════════════════════
        new("Media.Enabled", "Media Module", "وحدة الوسائط",
            "Enable media/file upload module", null, "Boolean", "false", "Modules", 600),

        new("Media.MaxStorageMB", "Max Storage (MB)", "الحد الأقصى للتخزين (ميجا)",
            "Maximum storage per tenant in MB (-1 = unlimited, 0 = none)", null, "Numeric", "0", "Quotas", 601),

        new("Media.MaxFileSizeMB", "Max File Size (MB)", "الحد الأقصى لحجم الملف (ميجا)",
            "Maximum single file upload size in MB", null, "Numeric", "0", "Quotas", 602),

        new("Media.ImageProcessing.Enabled", "Image Processing", "معالجة الصور",
            "Enable image resizing and thumbnail generation", null, "Boolean", "false", "Modules", 603),

        new("Media.AllowedTypes", "Allowed File Types", "أنواع الملفات المسموحة",
            "Allowed MIME types for uploads (comma-separated)", null, "String", "image/*,application/pdf,text/*", "Configuration", 604),
    ];
}
