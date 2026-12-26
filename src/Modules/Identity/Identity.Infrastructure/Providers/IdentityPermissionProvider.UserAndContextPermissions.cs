using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// End-user lifecycle and tenant context switching permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetUserAndContextPermissions() =>
        [
            // ═══ CUSTOMER ACCOUNT MANAGEMENT (10 permissions) ═══
            new PermissionDefinition(
                "customer-accounts",
                "view",
                "View customer accounts and their basic information.",
                "عرض حسابات العملاء ومعلوماتها الأساسية.",
                "View Customer Accounts",
                "عرض حسابات العملاء",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "create",
                "Create customer accounts directly.",
                "إنشاء حسابات العملاء مباشرة.",
                "Create Customer Account",
                "إنشاء حساب عميل",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "import",
                "Import customer accounts via Data Exchange Studio.",
                "استيراد حسابات العملاء عبر استوديو تبادل البيانات.",
                "Import Customer Accounts",
                "استيراد حسابات العملاء",
                "Customer Account Management",
                RequiredFeature: "Identity.BulkProvisioning"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "export",
                "Export customer account data via Data Exchange Studio.",
                "تصدير بيانات حسابات العملاء عبر استوديو تبادل البيانات.",
                "Export Customer Accounts",
                "تصدير حسابات العملاء",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "update",
                "Edit customer account details and status.",
                "تعديل بيانات حساب العميل وحالته.",
                "Update Customer Account",
                "تعديل حساب العميل",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "delete",
                "Mark a customer account as deleted.",
                "نقل حساب العميل إلى سلة المحذوفات.",
                "Delete Customer Account",
                "حذف حساب العميل",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "unlock",
                "Unlock a customer account after failed sign-in attempts.",
                "إلغاء قفل حساب العميل بعد محاولات تسجيل دخول فاشلة.",
                "Unlock Customer Account",
                "إلغاء قفل حساب العميل",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Unlock.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "reset_password",
                "Require a password reset for a customer account.",
                "فرض إعادة تعيين كلمة مرور حساب العميل.",
                "Reset Customer Account Password",
                "إعادة تعيين كلمة مرور حساب العميل",
                "Customer Account Management",
                RequiredFeature: "Identity.CustomerAccounts.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "impersonate",
                "Sign in on behalf of a customer.",
                "تسجيل الدخول نيابة عن العميل.",
                "Impersonate Customer Account",
                "انتحال صفة صاحب حساب العميل",
                "Customer Account Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "customer-accounts",
                "assign_group",
                "Add customer accounts to user groups or remove them.",
                "إضافة حسابات العملاء إلى مجموعات المستخدمين أو إزالتها منها.",
                "Assign Customer Account to Group",
                "تعيين حساب عميل لمجموعة",
                "Customer Account Management",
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
                "View and revoke registered devices for users and customer accounts.",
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
