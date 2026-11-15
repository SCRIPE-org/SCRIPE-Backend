using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Administrator, role, permission, and guardian permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetAdminAndRolePermissions() =>
        [
            // ═══ ADMIN MANAGEMENT (12 permissions) ═══
            new PermissionDefinition(
                "admins",
                "view",
                "View the list of system administrators and their basic information.",
                "عرض قائمة مشرفي النظام ومعلوماتهم الأساسية.",
                "View Admins",
                "عرض المشرفين",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "view_details",
                "View detailed profile, activity logs, and specific settings of an administrator.",
                "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمشرف.",
                "View Admin Details",
                "عرض تفاصيل المشرف",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "create",
                "Create new administrator accounts and assign initial roles.",
                "إنشاء حسابات مشرفين جديدة وتعيين الأدوار الأولية لهم.",
                "Create Admin",
                "إنشاء مشرف",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "update",
                "Modify existing administrator details, including contact info and status.",
                "تعديل تفاصيل المشرفين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                "Update Admin",
                "تعديل المشرف",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "delete",
                "Permanently remove an administrator account from the system.",
                "حذف حساب مشرف نهائياً من النظام.",
                "Delete Admin",
                "حذف المشرف",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "assign_roles",
                "Grant or revoke roles for an administrator, effectively changing their permissions.",
                "منح أو سحب الأدوار من المشرف، مما يغير صلاحياته بشكل فعال.",
                "Assign Roles",
                "تعيين الأدوار",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "reset_password",
                "Force a password reset for an administrator's account.",
                "فرض إعادة تعيين كلمة المرور لحساب المشرف.",
                "Reset Password",
                "إعادة تعيين كلمة المرور",
                "Admin Management",
                RequiredFeature: "Identity.Admins.ResetPassword.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_activate",
                "Activate multiple administrator accounts simultaneously.",
                "تفعيل حسابات مشرفين متعددة في وقت واحد.",
                "Bulk Activate",
                "تفعيل بالجملة",
                "Admin Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_deactivate",
                "Deactivate multiple administrator accounts simultaneously (suspend access).",
                "إلغاء تفعيل حسابات مشرفين متعددة في وقت واحد (تعليق الوصول).",
                "Bulk Deactivate",
                "إلغاء التفعيل بالجملة",
                "Admin Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_delete",
                "Delete multiple administrator accounts simultaneously.",
                "حذف حسابات مشرفين متعددة في وقت واحد.",
                "Bulk Delete",
                "حذف بالجملة",
                "Admin Management",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "impersonate",
                "Log in as another administrator to perform actions on their behalf.",
                "تسجيل الدخول كمشرف آخر للقيام بإجراءات نيابة عنه.",
                "Impersonate Admin",
                "انتحال صفة مشرف",
                "Admin Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "transfer",
                "Move an administrator account from one tenant to another.",
                "نقل حساب مشرف من مستأجر إلى آخر.",
                "Transfer Admin",
                "نقل مشرف",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Transfer.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "import",
                "Bulk import and onboard administrator accounts via Data Exchange Studio.",
                "استيراد وتهيئة حسابات المشرفين بشكل جماعي عبر استوديو تبادل البيانات.",
                "Import Admins",
                "استيراد المشرفين",
                "Admin Management",
                RequiredFeature: "Identity.BulkProvisioning"
            ),
            new PermissionDefinition(
                "admins",
                "export",
                "Export administrator directory data via Data Exchange Studio.",
                "تصدير بيانات دليل المشرفين عبر استوديو تبادل البيانات.",
                "Export Admins",
                "تصدير المشرفين",
                "Admin Management",
                RequiredFeature: "Identity.Admins.Enabled"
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
