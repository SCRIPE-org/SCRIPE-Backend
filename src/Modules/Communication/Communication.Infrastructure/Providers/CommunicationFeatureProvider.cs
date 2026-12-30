using Core.Application.Abstractions.Seeding;

namespace Communication.Infrastructure.Providers;

/// <summary>
/// Communication module feature provider.
/// </summary>
public sealed class CommunicationFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Communication";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Communication.Enabled",
                "Communication Module",
                "وحدة الاتصالات",
                "Enable communication module (emails, templates)",
                null,
                "Boolean",
                "false",
                "Modules",
                500
            ),
            new(
                "Communication.EmailTemplates.Enabled",
                "Email Templates",
                "قوالب البريد الإلكتروني",
                "Enable custom email/message template management",
                null,
                "Boolean",
                "false",
                "Modules",
                501
            ),
            new(
                "Communication.EmailTemplates.MaxPerTenant",
                "Max Templates",
                "الحد الأقصى للقوالب",
                "Maximum email templates per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                502
            ),
            new(
                "Communication.ManualEmails.Enabled",
                "Manual Emails",
                "إرسال البريد اليدوي",
                "Allow sending manual emails to users and customer accounts",
                null,
                "Boolean",
                "false",
                "Modules",
                503
            ),
            new(
                "Communication.ManualEmails.MaxPerDay",
                "Max Emails/Day",
                "الحد الأقصى للبريد يومياً",
                "Maximum manual emails per day per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                504
            ),
            new(
                "Communication.BulkEmails.Enabled",
                "Bulk Emails",
                "البريد الجماعي",
                "Allow sending bulk emails to multiple recipients at once",
                null,
                "Boolean",
                "false",
                "Modules",
                505
            ),
            new(
                "Communication.Notifications.Enabled",
                "Send Notifications",
                "إرسال الإشعارات",
                "Enable sending notifications from communication module",
                null,
                "Boolean",
                "false",
                "Modules",
                506
            ),
        ];
}
