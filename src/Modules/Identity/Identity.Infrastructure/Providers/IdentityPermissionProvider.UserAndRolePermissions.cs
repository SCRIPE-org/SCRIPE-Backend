using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Operational user, role, permission, and guardian permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetAdminAndRolePermissions() =>
        [
            // ═══ USER MANAGEMENT (14 permissions) ═══
            new PermissionDefinition(
                "users",
                "view",
                "View the list of operational users and their basic information.",
                "عرض قائمة المستخدمين التشغيليين ومعلوماتهم الأساسية.",
                "View Users",
                "عرض المستخدمين",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "view_details",
                "View detailed profile, activity logs, and specific settings of an operational user.",
                "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمستخدم.",
                "View User Details",
                "عرض تفاصيل المستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "create",
                "Create new operational user accounts and assign initial roles.",
                "إنشاء حسابات مستخدمين تشغيليين جديدة وتعيين الأدوار الأولية لهم.",
                "Create User",
                "إنشاء مستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "update",
                "Modify existing operational user details, including contact info and status.",
                "تعديل تفاصيل المستخدمين التشغيليين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                "Update User",
                "تعديل المستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "delete",
                "Permanently remove an operational user account from the system.",
                "حذف حساب مستخدم تشغيلي نهائياً من النظام.",
                "Delete User",
                "حذف المستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "assign_roles",
                "Grant or revoke roles for an operational user, effectively changing their permissions.",
                "منح أو سحب الأدوار من المستخدم، مما يغير صلاحياته بشكل فعال.",
                "Assign Roles",
                "تعيين الأدوار",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "reset_password",
                "Force a password reset for an operational user's account.",
                "فرض إعادة تعيين كلمة المرور لحساب المستخدم.",
                "Reset Password",
                "إعادة تعيين كلمة المرور",
                "User Management",
                RequiredFeature: "Identity.Users.ResetPassword.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "bulk_activate",
                "Activate multiple operational user accounts simultaneously.",
                "تفعيل حسابات مستخدمين تشغيليين متعددة في وقت واحد.",
                "Bulk Activate",
                "تفعيل بالجملة",
                "User Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "bulk_deactivate",
                "Deactivate multiple operational user accounts simultaneously (suspend access).",
                "إلغاء تفعيل حسابات مستخدمين تشغيليين متعددة في وقت واحد (تعليق الوصول).",
                "Bulk Deactivate",
                "إلغاء التفعيل بالجملة",
                "User Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "bulk_delete",
                "Delete multiple operational user accounts simultaneously.",
                "حذف حسابات مستخدمين تشغيليين متعددة في وقت واحد.",
                "Bulk Delete",
                "حذف بالجملة",
                "User Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "impersonate",
                "Log in as another operational user to perform actions on their behalf.",
                "تسجيل الدخول كمستخدم تشغيلي آخر للقيام بإجراءات نيابة عنه.",
                "Impersonate User",
                "انتحال صفة مستخدم",
                "User Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "transfer",
                "Move an operational user account from one tenant to another.",
                "نقل حساب مستخدم تشغيلي من مستأجر إلى آخر.",
                "Transfer User",
                "نقل مستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.Transfer.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "import",
                "Bulk import and onboard operational user accounts via Data Exchange Studio.",
                "استيراد وتهيئة حسابات المستخدمين التشغيليين بشكل جماعي عبر استوديو تبادل البيانات.",
                "Import Users",
                "استيراد المستخدمين",
                "User Management",
                RequiredFeature: "Identity.BulkProvisioning"
            ),
            new PermissionDefinition(
                "users",
                "export",
                "Export operational user directory data via Data Exchange Studio.",
                "تصدير بيانات دليل المستخدمين التشغيليين عبر استوديو تبادل البيانات.",
                "Export Users",
                "تصدير المستخدمين",
                "User Management",
                RequiredFeature: "Identity.Users.Enabled"
            ),
            // ═══ ROLE MANAGEMENT (6 permissions) ═══
            new PermissionDefinition(
                "roles",
                "view",
                "View defined roles and their assigned permissions.",
                "عرض الأدوار المعرفة والصلاحيات المخصصة لها.",
                "View Roles",
                "عرض الأدوار",
                "Role Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "create",
                "Define new roles and select their initial permission set.",
                "تعريف أدوار جديدة وتحديد مجموعة الصلاحيات الأولية لها.",
                "Create Role",
                "إنشاء دور",
                "Role Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "update",
                "Modify existing roles, changing their name or description.",
                "تعديل الأدوار الحالية، وتغيير أسمائها أو وصفها.",
                "Update Role",
                "تعديل الدور",
                "Role Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "delete",
                "Remove a role definition provided it is not assigned to active users.",
                "حذف تعريف الدور بشرط عدم تعيينه لمستخدمين نشطين.",
                "Delete Role",
                "حذف الدور",
                "Role Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "manage_permissions",
                "Add or remove specific permissions from an existing role.",
                "إضافة أو إزالة صلاحيات محددة من دور موجود.",
                "Manage Permissions",
                "إدارة الصلاحيات",
                "Role Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "clone",
                "Create a copy of an existing role to use as a template.",
                "إنشاء نسخة من دور موجود لاستخدامه كقالب.",
                "Clone Role",
                "نسخ دور",
                "Role Management",
                RequiredFeature: "Identity.Roles.Clone.Enabled"
            ),
        ];
}
