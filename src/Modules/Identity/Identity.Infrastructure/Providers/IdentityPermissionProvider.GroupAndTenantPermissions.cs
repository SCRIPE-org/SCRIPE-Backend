using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// User group, operational scope, and multi-tenant hierarchy permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetGroupAndTenantPermissions() =>
        [
            // ═══ USER GROUP MANAGEMENT (4 permissions) ═══
            new PermissionDefinition(
                "user_groups",
                "view",
                "View defined user groups and their assigned roles and restrictions.",
                "عرض مجموعات المستخدمين المعرفة والأدوار والقيود المخصصة لها.",
                "View User Groups",
                "عرض مجموعات المستخدمين",
                "User Group Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "create",
                "Create new user groups for batch permission assignment.",
                "إنشاء مجموعات مستخدمين جديدة لتعيين الصلاحيات بالجملة.",
                "Create User Group",
                "إنشاء مجموعة مستخدمين",
                "User Group Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "update",
                "Modify user groups, including members, roles, and restrictions.",
                "تعديل مجموعات المستخدمين، بما في ذلك الأعضاء والأدوار والقيود.",
                "Update User Group",
                "تعديل مجموعة المستخدمين",
                "User Group Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "delete",
                "Delete a user group definition.",
                "حذف تعريف مجموعة المستخدمين.",
                "Delete User Group",
                "حذف مجموعة المستخدمين",
                "User Group Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            // ═══ PERMISSION MANAGEMENT (1 permission) ═══
            new PermissionDefinition(
                "permissions",
                "view",
                "View the master list of all available system permissions.",
                "عرض القائمة الرئيسية لجميع صلاحيات النظام المتاحة.",
                "View Permissions",
                "عرض الصلاحيات",
                "Permission Management",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            // ═══ TENANT MANAGEMENT (13 permissions) ═══
            new PermissionDefinition(
                "tenants",
                "view_self",
                "View profile and basic statistics for own tenant workspace.",
                "عرض الملف التعريفي والإحصائيات الأساسية لمساحة عمل المستأجر الخاصة.",
                "View Own Tenant Profile",
                "عرض ملف المستأجر الخاص",
                "Tenant Management",
                IsGloballyAvailable: true
            ),
            new PermissionDefinition(
                "tenants",
                "view",
                "View the hierarchy and list of tenants in the system.",
                "عرض التسلسل الهرمي وقائمة المستأجرين في النظام.",
                "View Tenants",
                "عرض المستأجرين",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_details",
                "View detailed information and statistics for a specific tenant.",
                "عرض المعلومات التفصيلية والإحصائيات الخاصة بمستأجر معين.",
                "View Tenant Details",
                "عرض تفاصيل المستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_subTenants",
                "View the list of child/sub-tenants for a specific tenant.",
                "عرض قائمة المستأجرين الفرعيين لمستأجر معين.",
                "View Sub-Tenants",
                "عرض المستأجرين الفرعيين",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "drill_down",
                "Switch context to a child tenant (Enter Tenant World). Guard permission - no endpoint.",
                "التبديل إلى سياق مستأجر فرعي (دخول عالم المستأجر). صلاحية حماية - بدون نقطة نهاية.",
                "Drill Down",
                "الدخول للمستأجر",
                "Tenant Management",
                RequiredFeature: "Identity.DrillDown.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_admins",
                "View the list of administrators specific to a tenant.",
                "عرض قائمة المشرفين الخاصين بمستأجر معين.",
                "View Tenant Admins",
                "عرض مشرفي المستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_roles",
                "View the roles defined specifically within a tenant.",
                "عرض الأدوار المعرفة بشكل خاص داخل المستأجر.",
                "View Tenant Roles",
                "عرض أدوار المستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "create",
                "Provision a new tenant space within the system.",
                "توفير مساحة مستأجر جديدة داخل النظام.",
                "Create Tenant",
                "إنشاء مستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "update",
                "Update tenant details, branding, or contact information.",
                "تحديث تفاصيل المستأجر، العلامة التجارية، أو معلومات الاتصال.",
                "Update Tenant",
                "تعديل المستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "delete",
                "Permanently delete a tenant and all associated data.",
                "حذف مستأجر وجميع البيانات المرتبطة به نهائياً.",
                "Delete Tenant",
                "حذف المستأجر",
                "Tenant Management",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "cascade_delete",
                "Delete a tenant along with all its descendant tenants, admins, roles, and users.",
                "حذف مستأجر مع جميع المستأجرين الفرعيين والمسؤولين والأدوار والمستخدمين.",
                "Cascade Delete Tenant",
                "حذف متتالي للمستأجر",
                "Tenant Management",
                RequiredFeature: "Identity.CascadeDelete.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "manage_quotas",
                "Adjust limits on users, storage, or other resources for a tenant.",
                "تعديل حدود المستخدمين، التخزين، أو الموارد الأخرى للمستأجر.",
                "Manage Quotas",
                "إدارة الحصص",
                "Tenant Management",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "manage_settings",
                "Configure tenant-specific system settings and preferences.",
                "تكوين إعدادات وتفضيلات النظام الخاصة بالمستأجر.",
                "Manage Settings",
                "إدارة الإعدادات",
                "Tenant Management",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
        ];
}
