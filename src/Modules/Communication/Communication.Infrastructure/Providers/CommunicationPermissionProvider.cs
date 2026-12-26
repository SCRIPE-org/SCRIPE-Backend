using Core.Application.Abstractions.Seeding;

namespace Communication.Infrastructure.Providers;

/// <summary>
/// Communication module permission provider.
/// Owns all CRUD permissions for notifications, message-templates, emails, and webhooks.
/// </summary>
public sealed class CommunicationPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Communication";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ═══ NOTIFICATION MANAGEMENT (4 permissions) ═══
            new PermissionDefinition(
                "notifications",
                "view",
                "View notifications and unread count.",
                "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                "View Notifications",
                "عرض الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "create",
                "Send notifications to users or groups.",
                "إرسال إشعارات للمستخدمين أو المجموعات.",
                "Send Notifications",
                "إرسال الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "update",
                "Mark notifications as read and update preferences.",
                "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                "Update Notifications",
                "تحديث الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "delete",
                "Delete notifications permanently.",
                "حذف الإشعارات نهائياً.",
                "Delete Notifications",
                "حذف الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            // ═══ MESSAGE TEMPLATES (4 permissions) ═══
            new PermissionDefinition(
                "message-templates",
                "view",
                "View email/SMS message templates.",
                "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                "View Templates",
                "عرض القوالب",
                "Message Templates",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "create",
                "Create new message templates.",
                "إنشاء قوالب رسائل جديدة.",
                "Create Template",
                "إنشاء قالب",
                "Message Templates",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "update",
                "Modify existing message templates.",
                "تعديل قوالب الرسائل الحالية.",
                "Update Template",
                "تعديل قالب",
                "Message Templates",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "delete",
                "Delete message templates.",
                "حذف قوالب الرسائل.",
                "Delete Template",
                "حذف قالب",
                "Message Templates",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            // ═══ MANUAL EMAILS (2 permissions) ═══
            new PermissionDefinition(
                "emails",
                "view",
                "View sent email history and search recipients.",
                "عرض سجل البريد المرسل والبحث عن المستلمين.",
                "View Emails",
                "عرض الرسائل",
                "Manual Emails",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
            new PermissionDefinition(
                "emails",
                "create",
                "Compose and send manual emails to users or customer accounts.",
                "تأليف وإرسال رسائل بريد إلكتروني يدوياً للمشرفين أو المستخدمين.",
                "Send Email",
                "إرسال بريد إلكتروني",
                "Manual Emails",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
        }.AsReadOnly();
}
