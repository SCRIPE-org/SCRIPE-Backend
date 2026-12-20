using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// End-user lifecycle and tenant context switching permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetUserAndContextPermissions() =>
        [
            // ═══ USER MANAGEMENT (10 permissions) ═══
            new PermissionDefinition(
                "customer-accounts",
                "view",
                "View the list of end-users (clients) and their basic information.",
                "عرض قائمة المستخدمين النهائيين (العملاء) ومعلوماتهم الأساسية.",
                "View Users",
                "عرض المستخدمين",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "create",
                "Create new end-user accounts directly.",
                "إنشاء حسابات مستخدمين جدد مباشرة.",
                "Create User",
                "إنشاء مستخدم",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "import",
                "Bulk import and onboard end-user accounts via Data Exchange Studio.",
                "استيراد وتهيئة حسابات المستخدمين بشكل جماعي عبر استوديو تبادل البيانات.",
                "Import Users",
                "استيراد المستخدمين",
                "User Management",
                RequiredFeature: "Identity.BulkProvisioning"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "export",
                "Export end-user directory data via Data Exchange Studio.",
                "تصدير بيانات دليل المستخدمين عبر استوديو تبادل البيانات.",
                "Export Users",
                "تصدير المستخدمين",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "update",
                "Modify user account details, status, and profile information.",
                "تعديل تفاصيل حساب المستخدم والحالة ومعلومات الملف الشخصي.",
                "Update User",
                "تعديل المستخدم",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "delete",
                "Soft-delete a user account from the system.",
                "حذف حساب مستخدم من النظام (حذف ناعم).",
                "Delete User",
                "حذف المستخدم",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "unlock",
                "Unlock a user account that has been locked due to failed login attempts.",
                "إلغاء قفل حساب مستخدم تم قفله بسبب محاولات تسجيل دخول فاشلة.",
                "Unlock User",
                "إلغاء قفل المستخدم",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Unlock.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "reset_password",
                "Force a password reset for a user account.",
                "فرض إعادة تعيين كلمة المرور لحساب المستخدم.",
                "Reset User Password",
                "إعادة تعيين كلمة مرور المستخدم",
                "User Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "impersonate",
                "Log in as an end-user to perform actions on their behalf.",
                "تسجيل الدخول كمستخدم نهائي للقيام بإجراءات نيابة عنه.",
                "Impersonate User",
                "انتحال صفة مستخدم",
                "User Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "assign_group",
                "Assign or remove users from user groups.",
                "تعيين المستخدمين أو إزالتهم من مجموعات المستخدمين.",
                "Assign User to Group",
                "تعيين مستخدم لمجموعة",
                "User Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            // ═══ PROFILE (2 permissions — global self-service across all editions) ═══
            new PermissionDefinition(
                "profile",
                "view",
                "View own admin profile, activity history, and linked accounts.",
                "عرض ملف المشرف الشخصي وسجل النشاط والحسابات المرتبطة.",
                "View Profile",
                "عرض الملف الشخصي",
                "Profile",
                IsGloballyAvailable: true
            ),
            new PermissionDefinition(
                "profile",
                "update",
                "Update own admin profile details, password, and notification preferences.",
                "تحديث تفاصيل ملف المشرف الشخصي وكلمة المرور وتفضيلات الإشعارات.",
                "Update Profile",
                "تعديل الملف الشخصي",
                "Profile",
                IsGloballyAvailable: true
            ),
            // ═══ IDENTITY CONTEXT (tenant context, scoped grants, devices — global workspace capability) ═══
            new PermissionDefinition(
                "identity_context",
                "switch",
                "Switch active tenant membership context for cross-tenant operations.",
                "تبديل سياق العضوية النشطة للمستأجر للعمليات عبر المستأجرين.",
                "Switch Tenant Context",
                "تبديل سياق المستأجر",
                "Identity Context",
                IsGloballyAvailable: true
            ),
            new PermissionDefinition(
                "identity_context",
                "scopes_view",
                "View effective access scopes and active scope grants for admins.",
                "عرض نطاقات الوصول الفعلية ومنح النطاق النشطة للمشرفين.",
                "View Scope Grants",
                "عرض منح النطاق",
                "Identity Context",
                IsGloballyAvailable: true
            ),
            new PermissionDefinition(
                "identity_context",
                "scopes_manage",
                "Issue or revoke ad-hoc scope grants for admins.",
                "إصدار أو إلغاء منح النطاق المخصصة للمشرفين.",
                "Manage Scope Grants",
                "إدارة منح النطاق",
                "Identity Context",
                IsGloballyAvailable: true
            ),
            new PermissionDefinition(
                "identity_context",
                "devices_manage",
                "View and revoke registered devices for admins and users.",
                "عرض وإلغاء الأجهزة المسجلة للمشرفين والمستخدمين.",
                "Manage Devices",
                "إدارة الأجهزة",
                "Identity Context",
                IsGloballyAvailable: true
            ),
            // ═══ PLATFORM SECURITY (1 permission — unflagged global platform security operations) ═══
            new PermissionDefinition(
                "system.security",
                "manage",
                "Manage system-wide platform encryption keys and security operations.",
                "إدارة مفاتيح تشفير المنصة وعمليات الأمان على مستوى النظام.",
                "Manage Platform Security",
                "إدارة أمان المنصة",
                "Security Management",
                PlatformOnly: true,
                IsGloballyAvailable: true
            ),
        ];
}
