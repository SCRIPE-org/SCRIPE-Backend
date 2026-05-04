using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Smart permission seeder — syncs permission definitions on every startup.
/// • New permissions in code → inserted into DB + assigned to SYSTEM_SUPER_ADMIN
/// • Deleted permissions from DB → re-inserted
/// • Existing permissions → descriptions/names/category updated if changed
/// Natural key: Resource + Action (unique pair)
/// </summary>
public static class PermissionSeeder
{
    /// <summary>
    /// Sync all defined permissions with the database.
    /// Returns the full list of permissions for downstream use (role assignment).
    /// </summary>
    public static async Task<List<Permission>> SyncAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var definitions = GetDefinitions();
        var existingPermissions = await context.Permissions.ToListAsync(ct);

        // Build lookup by natural key (resource.action)
        var existingByKey = existingPermissions.ToDictionary(
            p => $"{p.Resource}.{p.Action}",
            StringComparer.OrdinalIgnoreCase
        );

        var inserted = 0;
        var updated = 0;
        var allPermissions = new List<Permission>();

        foreach (var def in definitions)
        {
            var key = $"{def.Resource}.{def.Action}";

            if (existingByKey.TryGetValue(key, out var existing))
            {
                // ── EXISTS — update metadata if changed ──
                var changed = false;

                if (existing.DescriptionEn != def.DescriptionEn)
                {
                    existing.DescriptionEn = def.DescriptionEn;
                    changed = true;
                }
                if (existing.DescriptionAr != def.DescriptionAr)
                {
                    existing.DescriptionAr = def.DescriptionAr;
                    changed = true;
                }
                if (existing.NameEn != def.NameEn)
                {
                    existing.NameEn = def.NameEn;
                    changed = true;
                }
                if (existing.NameAr != def.NameAr)
                {
                    existing.NameAr = def.NameAr;
                    changed = true;
                }
                if (existing.Category != def.Category)
                {
                    existing.Category = def.Category;
                    changed = true;
                }
                if (existing.RequiredModule != def.RequiredModule)
                {
                    existing.RequiredModule = def.RequiredModule;
                    changed = true;
                }
                if (existing.RequiredFeature != def.RequiredFeature)
                {
                    existing.RequiredFeature = def.RequiredFeature;
                    changed = true;
                }

                if (changed)
                    updated++;
                allPermissions.Add(existing);
            }
            else
            {
                // ── MISSING — insert new permission ──
                var perm = new Permission
                {
                    Id = Guid.NewGuid(),
                    Resource = def.Resource,
                    Action = def.Action,
                    DescriptionEn = def.DescriptionEn,
                    DescriptionAr = def.DescriptionAr,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    Category = def.Category,
                    RequiredModule = def.RequiredModule,
                    RequiredFeature = def.RequiredFeature,
                    DefaultScope = "own_tenant",
                    IsSystem = true,
                    IsActive = true,
                };
                await context.Permissions.AddAsync(perm, ct);
                allPermissions.Add(perm);
                inserted++;
            }
        }

        if (inserted > 0 || updated > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Permission sync complete: {Inserted} inserted, {Updated} updated, {Total} total",
                inserted,
                updated,
                allPermissions.Count
            );
        }
        else
        {
            logger.LogDebug(
                "Permission sync: all {Total} permissions up-to-date",
                allPermissions.Count
            );
        }

        return allPermissions;
    }

    // ═══════════════════════════════════════════════════════════
    //  PERMISSION DEFINITIONS — single source of truth
    //  To add a new permission: just add a new entry here.
    //  It will be auto-seeded and assigned to SYSTEM_SUPER_ADMIN
    //  on next application startup.
    // ═══════════════════════════════════════════════════════════

    public static List<PermissionDef> GetDefinitions() =>
        new()
        {
            // ═══ ADMIN MANAGEMENT (12 permissions) ═══
            P(
                "admins",
                "view",
                "View the list of system administrators and their basic information.",
                "عرض قائمة مشرفي النظام ومعلوماتهم الأساسية.",
                "Admin Management",
                "View Admins",
                "عرض المشرفين",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "view_details",
                "View detailed profile, activity logs, and specific settings of an administrator.",
                "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمشرف.",
                "Admin Management",
                "View Admin Details",
                "عرض تفاصيل المشرف",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "create",
                "Create new administrator accounts and assign initial roles.",
                "إنشاء حسابات مشرفين جديدة وتعيين الأدوار الأولية لهم.",
                "Admin Management",
                "Create Admin",
                "إنشاء مشرف",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "update",
                "Modify existing administrator details, including contact info and status.",
                "تعديل تفاصيل المشرفين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                "Admin Management",
                "Update Admin",
                "تعديل المشرف",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "delete",
                "Permanently remove an administrator account from the system.",
                "حذف حساب مشرف نهائياً من النظام.",
                "Admin Management",
                "Delete Admin",
                "حذف المشرف",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "assign_roles",
                "Grant or revoke roles for an administrator, effectively changing their permissions.",
                "منح أو سحب الأدوار من المشرف، مما يغير صلاحياته بشكل فعال.",
                "Admin Management",
                "Assign Roles",
                "تعيين الأدوار",
                requiredFeature: "Identity.Admins.Enabled"
            ),
            P(
                "admins",
                "reset_password",
                "Force a password reset for an administrator's account.",
                "فرض إعادة تعيين كلمة المرور لحساب المشرف.",
                "Admin Management",
                "Reset Password",
                "إعادة تعيين كلمة المرور",
                requiredFeature: "Identity.Admins.ResetPassword.Enabled"
            ),
            P(
                "admins",
                "bulk_activate",
                "Activate multiple administrator accounts simultaneously.",
                "تفعيل حسابات مشرفين متعددة في وقت واحد.",
                "Admin Management",
                "Bulk Activate",
                "تفعيل بالجملة",
                requiredFeature: "Identity.BulkOperations.Enabled"
            ),
            P(
                "admins",
                "bulk_deactivate",
                "Deactivate multiple administrator accounts simultaneously (suspend access).",
                "إلغاء تفعيل حسابات مشرفين متعددة في وقت واحد (تعليق الوصول).",
                "Admin Management",
                "Bulk Deactivate",
                "إلغاء التفعيل بالجملة",
                requiredFeature: "Identity.BulkOperations.Enabled"
            ),
            P(
                "admins",
                "bulk_delete",
                "Delete multiple administrator accounts simultaneously.",
                "حذف حسابات مشرفين متعددة في وقت واحد.",
                "Admin Management",
                "Bulk Delete",
                "حذف بالجملة",
                requiredFeature: "Identity.BulkOperations.Enabled"
            ),
            P(
                "admins",
                "impersonate",
                "Log in as another administrator to perform actions on their behalf.",
                "تسجيل الدخول كمشرف آخر للقيام بإجراءات نيابة عنه.",
                "Admin Management",
                "Impersonate Admin",
                "انتحال صفة مشرف",
                requiredFeature: "Identity.Impersonation.Enabled"
            ),
            P(
                "admins",
                "transfer",
                "Move an administrator account from one tenant to another.",
                "نقل حساب مشرف من مستأجر إلى آخر.",
                "Admin Management",
                "Transfer Admin",
                "نقل مشرف",
                requiredFeature: "Identity.Admins.Transfer.Enabled"
            ),
            // ═══ ROLE MANAGEMENT (6 permissions) ═══
            P(
                "roles",
                "view",
                "View defined roles and their assigned permissions.",
                "عرض الأدوار المعرفة والصلاحيات المخصصة لها.",
                "Role Management",
                "View Roles",
                "عرض الأدوار",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            P(
                "roles",
                "create",
                "Define new roles and select their initial permission set.",
                "تعريف أدوار جديدة وتحديد مجموعة الصلاحيات الأولية لها.",
                "Role Management",
                "Create Role",
                "إنشاء دور",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            P(
                "roles",
                "update",
                "Modify existing roles, changing their name or description.",
                "تعديل الأدوار الحالية، وتغيير أسمائها أو وصفها.",
                "Role Management",
                "Update Role",
                "تعديل الدور",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            P(
                "roles",
                "delete",
                "Remove a role definition provided it is not assigned to active users.",
                "حذف تعريف الدور بشرط عدم تعيينه لمستخدمين نشطين.",
                "Role Management",
                "Delete Role",
                "حذف الدور",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            P(
                "roles",
                "manage_permissions",
                "Add or remove specific permissions from an existing role.",
                "إضافة أو إزالة صلاحيات محددة من دور موجود.",
                "Role Management",
                "Manage Permissions",
                "إدارة الصلاحيات",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            P(
                "roles",
                "clone",
                "Create a copy of an existing role to use as a template.",
                "إنشاء نسخة من دور موجود لاستخدامه كقالب.",
                "Role Management",
                "Clone Role",
                "نسخ دور",
                requiredFeature: "Identity.Roles.Clone.Enabled"
            ),
            // ═══ USER GROUP MANAGEMENT (4 permissions) ═══
            P(
                "user_groups",
                "view",
                "View defined user groups and their assigned roles and restrictions.",
                "عرض مجموعات المستخدمين المعرفة والأدوار والقيود المخصصة لها.",
                "User Group Management",
                "View User Groups",
                "عرض مجموعات المستخدمين",
                requiredFeature: "Identity.UserGroups.Enabled"
            ),
            P(
                "user_groups",
                "create",
                "Create new user groups for batch permission assignment.",
                "إنشاء مجموعات مستخدمين جديدة لتعيين الصلاحيات بالجملة.",
                "User Group Management",
                "Create User Group",
                "إنشاء مجموعة مستخدمين",
                requiredFeature: "Identity.UserGroups.Enabled"
            ),
            P(
                "user_groups",
                "update",
                "Modify user groups, including members, roles, and restrictions.",
                "تعديل مجموعات المستخدمين، بما في ذلك الأعضاء والأدوار والقيود.",
                "User Group Management",
                "Update User Group",
                "تعديل مجموعة المستخدمين",
                requiredFeature: "Identity.UserGroups.Enabled"
            ),
            P(
                "user_groups",
                "delete",
                "Delete a user group definition.",
                "حذف تعريف مجموعة المستخدمين.",
                "User Group Management",
                "Delete User Group",
                "حذف مجموعة المستخدمين",
                requiredFeature: "Identity.UserGroups.Enabled"
            ),
            // ═══ PERMISSION MANAGEMENT (1 permission) ═══
            P(
                "permissions",
                "view",
                "View the master list of all available system permissions.",
                "عرض القائمة الرئيسية لجميع صلاحيات النظام المتاحة.",
                "Permission Management",
                "View Permissions",
                "عرض الصلاحيات",
                requiredFeature: "Identity.Roles.Enabled"
            ),
            // ═══ TENANT MANAGEMENT (12 permissions) ═══
            P(
                "tenants",
                "view",
                "View the hierarchy and list of tenants in the system.",
                "عرض التسلسل الهرمي وقائمة المستأجرين في النظام.",
                "Tenant Management",
                "View Tenants",
                "عرض المستأجرين",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "view_details",
                "View detailed information and statistics for a specific tenant.",
                "عرض المعلومات التفصيلية والإحصائيات الخاصة بمستأجر معين.",
                "Tenant Management",
                "View Tenant Details",
                "عرض تفاصيل المستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "view_subTenants",
                "View the list of child/sub-tenants for a specific tenant.",
                "عرض قائمة المستأجرين الفرعيين لمستأجر معين.",
                "Tenant Management",
                "View Sub-Tenants",
                "عرض المستأجرين الفرعيين",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "drill_down",
                "Switch context to a child tenant (Enter Tenant World). Guard permission - no endpoint.",
                "التبديل إلى سياق مستأجر فرعي (دخول عالم المستأجر). صلاحية حماية - بدون نقطة نهاية.",
                "Tenant Management",
                "Drill Down",
                "الدخول للمستأجر",
                requiredFeature: "Identity.DrillDown.Enabled"
            ),
            P(
                "tenants",
                "view_admins",
                "View the list of administrators specific to a tenant.",
                "عرض قائمة المشرفين الخاصين بمستأجر معين.",
                "Tenant Management",
                "View Tenant Admins",
                "عرض مشرفي المستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "view_roles",
                "View the roles defined specifically within a tenant.",
                "عرض الأدوار المعرفة بشكل خاص داخل المستأجر.",
                "Tenant Management",
                "View Tenant Roles",
                "عرض أدوار المستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "create",
                "Provision a new tenant space within the system.",
                "توفير مساحة مستأجر جديدة داخل النظام.",
                "Tenant Management",
                "Create Tenant",
                "إنشاء مستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "update",
                "Update tenant details, branding, or contact information.",
                "تحديث تفاصيل المستأجر، العلامة التجارية، أو معلومات الاتصال.",
                "Tenant Management",
                "Update Tenant",
                "تعديل المستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "delete",
                "Permanently delete a tenant and all associated data.",
                "حذف مستأجر وجميع البيانات المرتبطة به نهائياً.",
                "Tenant Management",
                "Delete Tenant",
                "حذف المستأجر",
                requiredFeature: "Tenancy.Management.Enabled"
            ),
            P(
                "tenants",
                "cascade_delete",
                "Delete a tenant along with all its descendant tenants, admins, roles, and users.",
                "حذف مستأجر مع جميع المستأجرين الفرعيين والمسؤولين والأدوار والمستخدمين.",
                "Tenant Management",
                "Cascade Delete Tenant",
                "حذف متتالي للمستأجر",
                requiredFeature: "Identity.CascadeDelete.Enabled"
            ),
            P(
                "tenants",
                "manage_quotas",
                "Adjust limits on users, storage, or other resources for a tenant.",
                "تعديل حدود المستخدمين، التخزين، أو الموارد الأخرى للمستأجر.",
                "Tenant Management",
                "Manage Quotas",
                "إدارة الحصص",
                requiredFeature: "Tenancy.Settings.Enabled"
            ),
            P(
                "tenants",
                "manage_settings",
                "Configure tenant-specific system settings and preferences.",
                "تكوين إعدادات وتفضيلات النظام الخاصة بالمستأجر.",
                "Tenant Management",
                "Manage Settings",
                "إدارة الإعدادات",
                requiredFeature: "Tenancy.Settings.Enabled"
            ),
            // ═══ MENU MANAGEMENT (7 permissions) ═══
            P(
                "menus",
                "view",
                "View the navigation menu structure configuration.",
                "عرض تكوين هيكل قائمة التنقل.",
                "Menu Management",
                "View Menus",
                "عرض القوائم",
                requiredFeature: "Identity.Dashboard.Enabled"
            ),
            P(
                "menus",
                "create",
                "Add new items to the system navigation menu.",
                "إضافة عناصر جديدة إلى قائمة تنقل النظام.",
                "Menu Management",
                "Create Menu",
                "إنشاء قائمة",
                requiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            P(
                "menus",
                "update",
                "Modify existing menu items, including labels and links.",
                "تعديل عناصر القائمة الحالية، بما في ذلك التسميات والروابط.",
                "Menu Management",
                "Update Menu",
                "تعديل القائمة",
                requiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            P(
                "menus",
                "delete",
                "Remove items from the system navigation menu.",
                "إزالة عناصر من قائمة تنقل النظام.",
                "Menu Management",
                "Delete Menu",
                "حذف القائمة",
                requiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            P(
                "menus",
                "manage_links",
                "Configure internal/external links associated with menu items.",
                "تكوين الروابط الداخلية/الخارجية المرتبطة بعناصر القائمة.",
                "Menu Management",
                "Manage Link Pages",
                "إدارة صفحات الروابط",
                requiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            P(
                "menus",
                "customize",
                "Customize personal menu layout, names, and visibility.",
                "تخصيص تخطيط وأسماء ورؤية القائمة الشخصية.",
                "Menu Management",
                "Customize Own Menu",
                "تخصيص القائمة الخاصة",
                requiredFeature: "Identity.Dashboard.Enabled"
            ),
            P(
                "menus",
                "customize_tenant",
                "Customize menu layout for all users in the tenant.",
                "تخصيص تخطيط القائمة لجميع مستخدمي المستأجر.",
                "Menu Management",
                "Customize Tenant Menu",
                "تخصيص قائمة المستأجر",
                requiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            // ═══ AUDIT MANAGEMENT (4 permissions) ═══
            P(
                "audit",
                "view",
                "Access and search the system security and activity logs.",
                "الوصول والبحث في سجلات أمان ونشاط النظام.",
                "Audit Management",
                "View Audit Logs",
                "عرض سجلات التدقيق",
                requiredFeature: "Identity.Audit.Enabled"
            ),
            P(
                "audit",
                "export",
                "Download audit logs for external compliance review.",
                "تنزيل سجلات التدقيق للمراجعة الخارجية والامتثال.",
                "Audit Management",
                "Export Audit Logs",
                "تصدير سجلات التدقيق",
                requiredFeature: "Identity.Audit.Export.Enabled"
            ),
            P(
                "audit",
                "view_children",
                "View audit logs for descendant tenants in the hierarchy.",
                "عرض سجلات التدقيق للمستأجرين الفرعيين في التسلسل الهرمي.",
                "Audit Management",
                "View Children Audit",
                "عرض تدقيق الأبناء",
                requiredFeature: "Identity.Audit.Enabled"
            ),
            P(
                "audit",
                "export_pdf",
                "Export audit logs as formatted PDF reports.",
                "تصدير سجلات التدقيق كتقارير PDF منسقة.",
                "Audit Management",
                "Export Audit PDF",
                "تصدير تدقيق PDF",
                requiredFeature: "Identity.Audit.Export.Enabled"
            ),
            // ═══ DASHBOARD (2 permissions) ═══
            P(
                "dashboard",
                "view",
                "Access the system overview dashboard with KPI cards and charts.",
                "الوصول إلى لوحة نظرة عامة على النظام مع بطاقات المؤشرات والرسوم البيانية.",
                "Dashboard",
                "View Dashboard",
                "عرض لوحة التحكم",
                requiredFeature: "Identity.Dashboard.Enabled"
            ),
            P(
                "dashboard",
                "view_system",
                "Access system-wide dashboard metrics across all tenants.",
                "الوصول إلى مقاييس لوحة التحكم على مستوى النظام عبر جميع المستأجرين.",
                "Dashboard",
                "View System Dashboard",
                "عرض لوحة التحكم الشاملة",
                requiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // ═══ SECURITY MONITORING (2 permissions) ═══
            P(
                "security",
                "view",
                "Access the security dashboard with failed login heatmaps, blocked IPs, and threat timelines.",
                "الوصول إلى لوحة الأمان مع خرائط حرارية لتسجيلات الدخول الفاشلة وعناوين IP المحظورة والجداول الزمنية للتهديدات.",
                "Security Monitoring",
                "View Security Dashboard",
                "عرض لوحة الأمان",
                requiredFeature: "Identity.SecurityPage.Enabled"
            ),
            P(
                "security",
                "manage_settings",
                "Configure security settings such as lockout policies and IP blocking rules.",
                "تكوين إعدادات الأمان مثل سياسات القفل وقواعد حظر عناوين IP.",
                "Security Monitoring",
                "Manage Security Settings",
                "إدارة إعدادات الأمان",
                requiredFeature: "Identity.SecurityPage.Enabled"
            ),
            // ═══ ANALYTICS (3 permissions) ═══
            P(
                "analytics",
                "view",
                "Access tenant analytics dashboard with metrics and charts for your own tenant.",
                "الوصول إلى لوحة تحليلات المستأجر مع مقاييس ورسوم بيانية لمستأجرك.",
                "Analytics",
                "View Analytics",
                "عرض التحليلات",
                requiredFeature: "Identity.Dashboard.Enabled"
            ),
            P(
                "analytics",
                "view_children",
                "View analytics for descendant tenants in the hierarchy.",
                "عرض تحليلات المستأجرين الفرعيين في التسلسل الهرمي.",
                "Analytics",
                "View Children Analytics",
                "عرض تحليلات الأبناء",
                requiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            P(
                "analytics",
                "export",
                "Export analytics data as CSV, Excel, or PDF reports.",
                "تصدير بيانات التحليلات كتقارير CSV أو Excel أو PDF.",
                "Analytics",
                "Export Analytics",
                "تصدير التحليلات",
                requiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // ═══ SYSTEM MANAGEMENT (2 permissions) ═══
            P(
                "system",
                "impersonate",
                "Gain emergency access to the system as a super administrator.",
                "الحصول على وصول طارئ للنظام بصفتك مدير النظام الاعلى.",
                "System Management",
                "System Impersonation",
                "انتحال صفة النظام",
                requiredFeature: "Identity.Impersonation.Enabled"
            ),
            P(
                "system",
                "manage_settings",
                "Configure global system parameters (SMTP, Security, etc.).",
                "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                "System Management",
                "System Settings",
                "إعدادات النظام",
                requiredFeature: "Tenancy.Settings.Enabled"
            ),
            // ═══ TENANT SETTINGS (2 permissions) ═══
            P(
                "tenant_settings",
                "view",
                "View configuration settings for your own tenant.",
                "عرض إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "View Tenant Settings",
                "عرض إعدادات المستأجر",
                requiredFeature: "Tenancy.Settings.Enabled"
            ),
            P(
                "tenant_settings",
                "update",
                "Modify configuration settings for your own tenant.",
                "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "Update Tenant Settings",
                "تعديل إعدادات المستأجر",
                requiredFeature: "Tenancy.Settings.Enabled"
            ),
            // ═══ RECYCLE BIN (2 permissions) ═══
            P(
                "recycle_bin",
                "view",
                "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                "Recycle Bin",
                "View Recycle Bin",
                "عرض سلة المحذوفات",
                requiredFeature: "Identity.RecycleBin.Enabled"
            ),
            P(
                "recycle_bin",
                "restore",
                "Restore soft-deleted items from the recycle bin back to active state.",
                "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                "Recycle Bin",
                "Restore Deleted Items",
                "استعادة العناصر المحذوفة",
                requiredFeature: "Identity.RecycleBin.Enabled"
            ),
            // ═══ NOTIFICATION MANAGEMENT (4 permissions) ═══
            P(
                "notifications",
                "view",
                "View notifications and unread count.",
                "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                "Notification Management",
                "View Notifications",
                "عرض الإشعارات",
                "Communication",
                requiredFeature: "Communication.Notifications.Enabled"
            ),
            P(
                "notifications",
                "create",
                "Send notifications to users or groups.",
                "إرسال إشعارات للمستخدمين أو المجموعات.",
                "Notification Management",
                "Send Notifications",
                "إرسال الإشعارات",
                "Communication",
                requiredFeature: "Communication.Notifications.Enabled"
            ),
            P(
                "notifications",
                "update",
                "Mark notifications as read and update preferences.",
                "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                "Notification Management",
                "Update Notifications",
                "تحديث الإشعارات",
                "Communication",
                requiredFeature: "Communication.Notifications.Enabled"
            ),
            P(
                "notifications",
                "delete",
                "Delete notifications permanently.",
                "حذف الإشعارات نهائياً.",
                "Notification Management",
                "Delete Notifications",
                "حذف الإشعارات",
                "Communication",
                requiredFeature: "Communication.Notifications.Enabled"
            ),
            // ═══ MESSAGE TEMPLATES (4 permissions) ═══
            P(
                "message-templates",
                "view",
                "View email/SMS message templates.",
                "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                "Messaging",
                "View Templates",
                "عرض القوالب",
                "Communication",
                requiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            P(
                "message-templates",
                "create",
                "Create new message templates.",
                "إنشاء قوالب رسائل جديدة.",
                "Messaging",
                "Create Template",
                "إنشاء قالب",
                "Communication",
                requiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            P(
                "message-templates",
                "update",
                "Modify existing message templates.",
                "تعديل قوالب الرسائل الحالية.",
                "Messaging",
                "Update Template",
                "تعديل قالب",
                "Communication",
                requiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            P(
                "message-templates",
                "delete",
                "Delete message templates.",
                "حذف قوالب الرسائل.",
                "Messaging",
                "Delete Template",
                "حذف قالب",
                "Communication",
                requiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            // ═══ MANUAL EMAILS (2 permissions) ═══
            P(
                "emails",
                "view",
                "View sent email history and search recipients.",
                "عرض سجل البريد المرسل والبحث عن المستلمين.",
                "Messaging",
                "View Emails",
                "عرض الرسائل",
                "Communication",
                requiredFeature: "Communication.ManualEmails.Enabled"
            ),
            P(
                "emails",
                "create",
                "Compose and send manual emails to admins or users.",
                "تأليف وإرسال رسائل بريد إلكتروني يدويًا للمشرفين أو المستخدمين.",
                "Messaging",
                "Send Email",
                "إرسال بريد إلكتروني",
                "Communication",
                requiredFeature: "Communication.ManualEmails.Enabled"
            ),
            // ═══ WEBHOOK MANAGEMENT (4 permissions) ═══
            P(
                "webhooks",
                "view",
                "View webhook subscriptions, delivery logs, and available events.",
                "عرض اشتراكات الويب هوك وسجلات التسليم والأحداث المتاحة.",
                "Webhooks",
                "View Webhooks",
                "عرض الويب هوك",
                "Communication",
                requiredFeature: "Communication.Webhooks.Enabled"
            ),
            P(
                "webhooks",
                "create",
                "Create new webhook subscriptions for event notifications.",
                "إنشاء اشتراكات ويب هوك جديدة لإشعارات الأحداث.",
                "Webhooks",
                "Create Webhook",
                "إنشاء ويب هوك",
                "Communication",
                requiredFeature: "Communication.Webhooks.Enabled"
            ),
            P(
                "webhooks",
                "update",
                "Modify webhook subscriptions, toggle active state, rotate secrets, and send test pings.",
                "تعديل اشتراكات الويب هوك، تبديل الحالة النشطة، تدوير المفاتيح السرية، وإرسال اختبارات.",
                "Webhooks",
                "Update Webhook",
                "تعديل ويب هوك",
                "Communication",
                requiredFeature: "Communication.Webhooks.Enabled"
            ),
            P(
                "webhooks",
                "delete",
                "Delete webhook subscriptions and all associated delivery logs.",
                "حذف اشتراكات الويب هوك وجميع سجلات التسليم المرتبطة بها.",
                "Webhooks",
                "Delete Webhook",
                "حذف ويب هوك",
                "Communication",
                requiredFeature: "Communication.Webhooks.Enabled"
            ),
            // ═══ FEATURE MANAGEMENT (4 permissions) ═══
            P(
                "features",
                "view",
                "View the list of features and their basic information.",
                "عرض قائمة Features ومعلوماتهم الأساسية.",
                "Feature Management",
                "View Features",
                "عرض Features",
                "Entitlements",
                requiredFeature: "Entitlements.Features.Enabled"
            ),
            P(
                "features",
                "create",
                "Create new feature records.",
                "إنشاء سجلات Feature جديدة.",
                "Feature Management",
                "Create Feature",
                "إنشاء Feature",
                "Entitlements",
                requiredFeature: "Entitlements.Features.Enabled"
            ),
            P(
                "features",
                "update",
                "Modify existing feature details.",
                "تعديل تفاصيل Feature الحالي.",
                "Feature Management",
                "Update Feature",
                "تعديل Feature",
                "Entitlements",
                requiredFeature: "Entitlements.Features.Enabled"
            ),
            P(
                "features",
                "delete",
                "Delete a feature record (soft delete).",
                "حذف سجل Feature (حذف مؤقت).",
                "Feature Management",
                "Delete Feature",
                "حذف Feature",
                "Entitlements",
                requiredFeature: "Entitlements.Features.Enabled"
            ),
            // ═══ EDITION MANAGEMENT (5 permissions) ═══
            P(
                "editions",
                "view",
                "View the list of editions and their feature configurations.",
                "عرض قائمة الإصدارات وتكويناتها.",
                "Edition Management",
                "View Editions",
                "عرض الإصدارات",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "editions",
                "create",
                "Create new editions with feature bundles.",
                "إنشاء إصدارات جديدة مع حزم الميزات.",
                "Edition Management",
                "Create Edition",
                "إنشاء إصدار",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "editions",
                "update",
                "Modify edition details and feature values.",
                "تعديل تفاصيل الإصدار وقيم الميزات.",
                "Edition Management",
                "Update Edition",
                "تعديل إصدار",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "editions",
                "delete",
                "Delete an edition (soft delete).",
                "حذف إصدار (حذف مؤقت).",
                "Edition Management",
                "Delete Edition",
                "حذف إصدار",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "editions",
                "assign",
                "Assign an edition to a tenant subscription.",
                "تعيين إصدار لاشتراك مستأجر.",
                "Edition Management",
                "Assign Edition",
                "تعيين إصدار",
                "Entitlements",
                requiredFeature: "Entitlements.Subscriptions.Enabled"
            ),
            // ═══ FEATURE OVERRIDE MANAGEMENT (2 permissions) ═══
            P(
                "features",
                "override",
                "Set or remove per-tenant feature overrides (custom deals).",
                "تعيين أو إزالة تجاوزات الميزات لكل مستأجر (صفقات مخصصة).",
                "Feature Management",
                "Override Features",
                "تجاوز الميزات",
                "Entitlements",
                requiredFeature: "Entitlements.TenantOverrides.Enabled"
            ),
            P(
                "features",
                "resolve",
                "View resolved (effective) feature values for a tenant.",
                "عرض قيم الميزات الفعلية (المحسوبة) للمستأجر.",
                "Feature Management",
                "Resolve Features",
                "حساب الميزات",
                "Entitlements",
                requiredFeature: "Entitlements.TenantOverrides.Enabled"
            ),
            // ═══ BUNDLE MANAGEMENT (5 permissions) ═══
            P(
                "bundles",
                "view",
                "View the list of permission bundles.",
                "عرض قائمة حزم الصلاحيات.",
                "Bundle Management",
                "View Bundles",
                "عرض الحزم",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "bundles",
                "view_details",
                "View detailed permission and feature rules of a bundle.",
                "عرض قواعد الصلاحيات والميزات التفصيلية لحزمة.",
                "Bundle Management",
                "View Bundle Details",
                "عرض تفاصيل الحزمة",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "bundles",
                "create",
                "Create a new permission bundle with grant/deny rules.",
                "إنشاء حزمة صلاحيات جديدة مع قواعد منح/رفض.",
                "Bundle Management",
                "Create Bundle",
                "إنشاء حزمة",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "bundles",
                "update",
                "Modify an existing bundle's rules and settings.",
                "تعديل قواعد وإعدادات حزمة موجودة.",
                "Bundle Management",
                "Update Bundle",
                "تعديل الحزمة",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            P(
                "bundles",
                "delete",
                "Soft-delete a permission bundle.",
                "حذف حزمة الصلاحيات.",
                "Bundle Management",
                "Delete Bundle",
                "حذف الحزمة",
                "Entitlements",
                requiredFeature: "Entitlements.Editions.Enabled"
            ),
            // ═══ SUBSCRIPTION MANAGEMENT (2 permissions) ═══
            P(
                "subscriptions",
                "view",
                "View all tenant subscriptions, pricing, and MRR overview.",
                "عرض جميع اشتراكات المستأجرين والتسعير ونظرة عامة على الإيرادات الشهرية.",
                "Subscription Management",
                "View Subscriptions",
                "عرض الاشتراكات",
                "Entitlements",
                requiredFeature: "Entitlements.Subscriptions.Enabled"
            ),
            P(
                "subscriptions",
                "assign",
                "Assign, change, renew, suspend, or cancel tenant subscriptions.",
                "تعيين أو تغيير أو تجديد أو تعليق أو إلغاء اشتراكات المستأجرين.",
                "Subscription Management",
                "Manage Subscriptions",
                "إدارة الاشتراكات",
                "Entitlements",
                requiredFeature: "Entitlements.Subscriptions.Enabled"
            ),
            // ═══ IDENTITY PROVIDER MANAGEMENT (4 permissions) ═══
            P(
                "identity_providers",
                "view",
                "View configured external identity providers (OIDC, OAuth2, SAML).",
                "عرض موفري الهوية الخارجيين المكونين (OIDC, OAuth2, SAML).",
                "Identity Provider Management",
                "View Identity Providers",
                "عرض موفري الهوية",
                requiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            P(
                "identity_providers",
                "create",
                "Configure a new external identity provider for SSO login.",
                "تكوين موفر هوية خارجي جديد لتسجيل الدخول الأحادي.",
                "Identity Provider Management",
                "Create Identity Provider",
                "إنشاء موفر هوية",
                requiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            P(
                "identity_providers",
                "update",
                "Modify identity provider configuration, claim mappings, and branding.",
                "تعديل تكوين موفر الهوية وتعيينات المطالبات والعلامة التجارية.",
                "Identity Provider Management",
                "Update Identity Provider",
                "تعديل موفر الهوية",
                requiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            P(
                "identity_providers",
                "delete",
                "Remove an identity provider configuration from the system.",
                "إزالة تكوين موفر هوية من النظام.",
                "Identity Provider Management",
                "Delete Identity Provider",
                "حذف موفر الهوية",
                requiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            // ═══ OAUTH APPLICATION MANAGEMENT (4 permissions) ═══
            P(
                "oauth_apps",
                "view",
                "View registered third-party OAuth applications (OIDC Server clients).",
                "عرض تطبيقات OAuth المسجلة من أطراف ثالثة (عملاء خادم OIDC).",
                "OAuth Application Management",
                "View OAuth Apps",
                "عرض تطبيقات OAuth",
                requiredFeature: "Identity.OAuthApps.Enabled"
            ),
            P(
                "oauth_apps",
                "create",
                "Register a new third-party application to authenticate via NEXORA.",
                "تسجيل تطبيق جديد من طرف ثالث للمصادقة عبر NEXORA.",
                "OAuth Application Management",
                "Create OAuth App",
                "إنشاء تطبيق OAuth",
                requiredFeature: "Identity.OAuthApps.Enabled"
            ),
            P(
                "oauth_apps",
                "update",
                "Modify OAuth application settings, redirect URIs, and secret regeneration.",
                "تعديل إعدادات تطبيق OAuth وعناوين URI للتحويل وإعادة إنشاء المفتاح السري.",
                "OAuth Application Management",
                "Update OAuth App",
                "تعديل تطبيق OAuth",
                requiredFeature: "Identity.OAuthApps.Enabled"
            ),
            P(
                "oauth_apps",
                "delete",
                "Remove a registered OAuth application.",
                "إزالة تطبيق OAuth مسجل.",
                "OAuth Application Management",
                "Delete OAuth App",
                "حذف تطبيق OAuth",
                requiredFeature: "Identity.OAuthApps.Enabled"
            ),

            // ═══ THEME MANAGEMENT (4 permissions) ═══
            P(
                "themes",
                "view",
                "Browse and view the theme marketplace and manage themes.",
                "تصفح وعرض سوق السمات وإدارة السمات.",
                "Theme Management",
                "View Themes",
                "عرض السمات",
                requiredFeature: "Identity.ThemeMarketplace.Enabled"
            ),
            P(
                "themes",
                "create",
                "Create new marketplace themes.",
                "إنشاء سمات جديدة في السوق.",
                "Theme Management",
                "Create Theme",
                "إنشاء سمة",
                requiredFeature: "Identity.ThemeMarketplace.Enabled"
            ),
            P(
                "themes",
                "update",
                "Modify existing marketplace themes, deprecate, reorder.",
                "تعديل السمات الموجودة في السوق وإيقافها وإعادة ترتيبها.",
                "Theme Management",
                "Update Theme",
                "تعديل سمة",
                requiredFeature: "Identity.ThemeMarketplace.Enabled"
            ),
            P(
                "themes",
                "delete",
                "Delete marketplace themes (soft delete).",
                "حذف السمات من السوق (حذف مؤقت).",
                "Theme Management",
                "Delete Theme",
                "حذف سمة",
                requiredFeature: "Identity.ThemeMarketplace.Enabled"
            ),
            // ═══ DASHBOARD BUILDER (7 permissions) ═══
            P(
                "settings",
                "dashboard_builder.view",
                "View the Dashboard Builder in the Customizer Studio to inspect current dashboard settings.",
                "عرض منشئ لوحة التحكم في استوديو التخصيص لمراجعة إعدادات لوحة التحكم الحالية.",
                "Dashboard Builder",
                "View Dashboard Builder",
                "عرض منشئ لوحة التحكم",
                requiredFeature: "Identity.DashboardBuilder.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.update",
                "Modify dashboard theme settings including colors, layouts, component styles, and behavior toggles.",
                "تعديل إعدادات سمة لوحة التحكم بما في ذلك الألوان والتخطيطات وأنماط المكونات ومفاتيح السلوك.",
                "Dashboard Builder",
                "Update Dashboard Settings",
                "تعديل إعدادات لوحة التحكم",
                requiredFeature: "Identity.DashboardBuilder.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.publish",
                "Publish draft dashboard settings to live, applying them as tenant defaults for all admins.",
                "نشر مسودة إعدادات لوحة التحكم للعرض المباشر وتطبيقها كإعدادات افتراضية للمستأجر لجميع المشرفين.",
                "Dashboard Builder",
                "Publish Dashboard Settings",
                "نشر إعدادات لوحة التحكم",
                requiredFeature: "Identity.DashboardBuilder.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.admin_override",
                "Configure which dashboard settings individual admins can override via AllowAdminThemeOverride and path whitelists.",
                "تكوين إعدادات لوحة التحكم التي يمكن للمشرفين الأفراد تجاوزها عبر السماح بتجاوز سمة المشرف وقوائم المسارات المسموح بها.",
                "Dashboard Builder",
                "Configure Admin Overrides",
                "تكوين تجاوزات المشرفين",
                requiredFeature: "Identity.DashboardBuilder.AdminOverride.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.presets",
                "Browse and apply dashboard presets from the preset gallery.",
                "تصفح وتطبيق إعدادات لوحة التحكم المسبقة من معرض الإعدادات المسبقة.",
                "Dashboard Builder",
                "Use Dashboard Presets",
                "استخدام الإعدادات المسبقة",
                requiredFeature: "Identity.DashboardBuilder.Presets.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.save_presets",
                "Save the current dashboard configuration as a reusable custom preset.",
                "حفظ تكوين لوحة التحكم الحالي كإعداد مسبق مخصص قابل لإعادة الاستخدام.",
                "Dashboard Builder",
                "Save Custom Presets",
                "حفظ الإعدادات المسبقة المخصصة",
                requiredFeature: "Identity.DashboardBuilder.Presets.Enabled"
            ),
            P(
                "settings",
                "dashboard_builder.export",
                "Export dashboard settings as JSON and import external configurations.",
                "تصدير إعدادات لوحة التحكم بصيغة JSON واستيراد تكوينات خارجية.",
                "Dashboard Builder",
                "Export/Import Settings",
                "تصدير/استيراد الإعدادات",
                requiredFeature: "Identity.DashboardBuilder.ExportImport.Enabled"
            ),

            // ═══ USER MANAGEMENT (4 permissions) ═══
            P(
                "users",
                "view",
                "View list of client/end users and their profile information.",
                "عرض قائمة المستخدمين النهائيين ومعلومات ملفاتهم الشخصية.",
                "User Management",
                "View Users",
                "عرض المستخدمين",
                requiredFeature: "Identity.Users.Enabled"
            ),
            P(
                "users",
                "update",
                "Modify client user profile details and status.",
                "تعديل تفاصيل وحالة الملف الشخصي للمستخدم.",
                "User Management",
                "Update Users",
                "تعديل المستخدمين",
                requiredFeature: "Identity.Users.Enabled"
            ),
            P(
                "users",
                "delete",
                "Soft-delete client user accounts.",
                "حذف حسابات المستخدمين مؤقتاً.",
                "User Management",
                "Delete Users",
                "حذف المستخدمين",
                requiredFeature: "Identity.Users.Enabled"
            ),
            P(
                "users",
                "unlock",
                "Unlock locked client user accounts after failed login attempts.",
                "فتح حسابات المستخدمين المغلقة بعد محاولات تسجيل دخول فاشلة.",
                "User Management",
                "Unlock Users",
                "فتح حسابات المستخدمين",
                requiredFeature: "Identity.Users.Enabled"
            ),
            // ═══ BILLING MANAGEMENT (4 permissions) ═══
            P(
                "invoices",
                "view",
                "View invoices and billing history for tenants.",
                "عرض الفواتير وسجل الفوترة للمستأجرين.",
                "Billing Management",
                "View Invoices",
                "عرض الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "invoices",
                "export",
                "Export invoices as PDF or CSV for accounting purposes.",
                "تصدير الفواتير بصيغة PDF أو CSV لأغراض المحاسبة.",
                "Billing Management",
                "Export Invoices",
                "تصدير الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Export.Enabled"
            ),
            P(
                "transactions",
                "view",
                "View payment transaction history and gateway details.",
                "عرض سجل معاملات الدفع وتفاصيل بوابة الدفع.",
                "Billing Management",
                "View Transactions",
                "عرض المعاملات المالية",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "billing",
                "manage",
                "Manage billing settings, generate payment links, and issue manual invoices.",
                "إدارة إعدادات الفوترة وإنشاء روابط الدفع وإصدار الفواتير اليدوية.",
                "Billing Management",
                "Manage Billing",
                "إدارة الفوترة",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "invoices",
                "manage",
                "Download, send, or manage tenant invoices.",
                "تنزيل أو إرسال أو إدارة فواتير المستأجر.",
                "Billing Management",
                "Manage Invoices",
                "إدارة الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "payment_gateways",
                "manage",
                "View and manage payment gateway configurations and statuses.",
                "عرض وإدارة تكوينات وحالات بوابات الدفع.",
                "Billing Management",
                "Manage Payment Gateways",
                "إدارة بوابات الدفع",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            // ═══ TIER 2: TENANT PLAN MANAGEMENT (4 permissions) ═══
            P(
                "tenant_plans",
                "view",
                "View the plans a tenant has defined for their end-users.",
                "عرض الخطط التي حددها المستأجر لمستخدميه النهائيين.",
                "User Subscription Management",
                "View Tenant Plans",
                "عرض خطط المستأجر",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plans",
                "create",
                "Create new subscription plans for a tenant's end-users.",
                "إنشاء خطط اشتراك جديدة للمستخدمين النهائيين للمستأجر.",
                "User Subscription Management",
                "Create Tenant Plan",
                "إنشاء خطة مستأجر",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plans",
                "update",
                "Modify or deactivate an existing tenant subscription plan.",
                "تعديل أو إلغاء تفعيل خطة اشتراك مستأجر موجودة.",
                "User Subscription Management",
                "Update Tenant Plan",
                "تعديل خطة مستأجر",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plans",
                "delete",
                "Delete a tenant subscription plan (blocked if subscribers exist).",
                "حذف خطة اشتراك مستأجر (محظور إذا كان هناك مشتركون).",
                "User Subscription Management",
                "Delete Tenant Plan",
                "حذف خطة مستأجر",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ TIER 2: USER SUBSCRIPTION MANAGEMENT (4 permissions) ═══
            P(
                "user_subscriptions",
                "view",
                "View the list of users subscribed to tenant plans.",
                "عرض قائمة المستخدمين المشتركين في خطط المستأجر.",
                "User Subscription Management",
                "View User Subscriptions",
                "عرض اشتراكات المستخدمين",
                "Entitlements",
                requiredFeature: "Entitlements.UserSubscriptions.Enabled"
            ),
            P(
                "user_subscriptions",
                "create",
                "Assign a user to a tenant subscription plan.",
                "تعيين مستخدم إلى خطة اشتراك مستأجر.",
                "User Subscription Management",
                "Assign User Subscription",
                "تعيين اشتراك مستخدم",
                "Entitlements",
                requiredFeature: "Entitlements.UserSubscriptions.Enabled"
            ),
            P(
                "user_subscriptions",
                "update",
                "Cancel or renew a user's subscription to a tenant plan.",
                "إلغاء أو تجديد اشتراك مستخدم في خطة مستأجر.",
                "User Subscription Management",
                "Manage User Subscription",
                "إدارة اشتراك مستخدم",
                "Entitlements",
                requiredFeature: "Entitlements.UserSubscriptions.Enabled"
            ),
            P(
                "user_subscriptions",
                "delete",
                "Hard-remove a user subscription record (use cancel for soft lifecycle management).",
                "حذف سجل اشتراك مستخدم بشكل دائم (استخدم الإلغاء لإدارة دورة الحياة).",
                "User Subscription Management",
                "Delete User Subscription",
                "حذف اشتراك مستخدم",
                "Entitlements",
                requiredFeature: "Entitlements.UserSubscriptions.Enabled"
            ),
            // ═══ TIER 2: TENANT FEATURE DEFINITIONS (4 permissions) ═══
            P(
                "tenant_feature_definitions",
                "view",
                "View the feature definition catalog that tenants use to configure their plans.",
                "عرض كتالوج تعريفات الميزات الذي يستخدمه المستأجرون لتكوين خططهم.",
                "User Subscription Management",
                "View Feature Definitions",
                "عرض تعريفات الميزات",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_feature_definitions",
                "create",
                "Create new feature definitions in the tenant's feature catalog.",
                "إنشاء تعريفات ميزات جديدة في كتالوج ميزات المستأجر.",
                "User Subscription Management",
                "Create Feature Definition",
                "إنشاء تعريف ميزة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_feature_definitions",
                "update",
                "Modify an existing feature definition in the tenant's catalog.",
                "تعديل تعريف ميزة موجود في كتالوج المستأجر.",
                "User Subscription Management",
                "Update Feature Definition",
                "تعديل تعريف ميزة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_feature_definitions",
                "delete",
                "Delete a feature definition (blocked if assigned to active plans).",
                "حذف تعريف ميزة (محظور إذا كان مخصصاً لخطط نشطة).",
                "User Subscription Management",
                "Delete Feature Definition",
                "حذف تعريف ميزة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ TIER 2: TENANT PLAN PROMOTIONS (4 permissions) ═══
            P(
                "tenant_plan_promotions",
                "view",
                "View discount codes and promotional offers linked to tenant plans.",
                "عرض رموز الخصم والعروض الترويجية المرتبطة بخطط المستأجر.",
                "User Subscription Management",
                "View Plan Promotions",
                "عرض عروض الخطة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plan_promotions",
                "create",
                "Create new discount codes or promotional offers for tenant plans.",
                "إنشاء رموز خصم جديدة أو عروض ترويجية لخطط المستأجر.",
                "User Subscription Management",
                "Create Plan Promotion",
                "إنشاء عرض خطة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plan_promotions",
                "update",
                "Update existing promotional codes, discount values, or expiry dates.",
                "تحديث رموز الترويج الحالية أو قيم الخصم أو تواريخ الانتهاء.",
                "User Subscription Management",
                "Update Plan Promotion",
                "تعديل عرض خطة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            P(
                "tenant_plan_promotions",
                "delete",
                "Delete a promotional code from a tenant plan.",
                "حذف رمز ترويجي من خطة مستأجر.",
                "User Subscription Management",
                "Delete Plan Promotion",
                "حذف عرض خطة",
                "Entitlements",
                requiredFeature: "Entitlements.TenantPlans.Enabled"
            ),
            // ═══ STRIPE CONNECT MANAGEMENT (4 permissions) ═══
            P(
                "stripe_connect",
                "view",
                "View Stripe Connect accounts, onboarding status, and commission rates for tenants.",
                "عرض حسابات Stripe Connect وحالة التسجيل ومعدلات العمولة للمستأجرين.",
                "Stripe Connect",
                "View Connect Accounts",
                "عرض حسابات Connect",
                "Entitlements",
                requiredFeature: "Entitlements.StripeConnect.Enabled"
            ),
            P(
                "stripe_connect",
                "create",
                "Create Stripe Connect Express accounts for tenants and initiate onboarding.",
                "إنشاء حسابات Stripe Connect Express للمستأجرين وبدء عملية التسجيل.",
                "Stripe Connect",
                "Create Connect Account",
                "إنشاء حساب Connect",
                "Entitlements",
                requiredFeature: "Entitlements.StripeConnect.Enabled"
            ),
            P(
                "stripe_connect",
                "update",
                "Update Connect account settings, commission rates, and refresh onboarding links.",
                "تحديث إعدادات حساب Connect ومعدلات العمولة وتحديث روابط التسجيل.",
                "Stripe Connect",
                "Update Connect Account",
                "تعديل حساب Connect",
                "Entitlements",
                requiredFeature: "Entitlements.StripeConnect.Enabled"
            ),
            P(
                "stripe_connect",
                "delete",
                "Deactivate or remove a Stripe Connect account from a tenant.",
                "إلغاء تفعيل أو إزالة حساب Stripe Connect من مستأجر.",
                "Stripe Connect",
                "Delete Connect Account",
                "حذف حساب Connect",
                "Entitlements",
                requiredFeature: "Entitlements.StripeConnect.Enabled"
            ),
            // ═══ COMMISSION MANAGEMENT (2 permissions) ═══
            P(
                "commissions",
                "view",
                "View platform commission dashboard, trends, and per-tenant revenue analytics.",
                "عرض لوحة تحكم عمولات المنصة والاتجاهات وتحليلات الإيرادات لكل مستأجر.",
                "Commission Management",
                "View Commissions",
                "عرض العمولات",
                "Entitlements",
                requiredFeature: "Entitlements.Commissions.Enabled"
            ),
            P(
                "commissions",
                "export",
                "Export commission reports and financial data for accounting.",
                "تصدير تقارير العمولات والبيانات المالية للمحاسبة.",
                "Commission Management",
                "Export Commissions",
                "تصدير العمولات",
                "Entitlements",
                requiredFeature: "Entitlements.Commissions.Enabled"
            ),
            P(
                "commissions",
                "manage",
                "Retry failed commission invoice charges and manage payment collection.",
                "إعادة محاولة تحصيل فواتير العمولات الفاشلة وإدارة التحصيل.",
                "Commission Management",
                "Manage Commissions",
                "إدارة العمولات",
                "Entitlements",
                requiredFeature: "Entitlements.Commissions.Enabled"
            ),
            P(
                "commissions",
                "waive",
                "Waive commission invoices and write off outstanding commission balances.",
                "التنازل عن فواتير العمولات وشطب أرصدة العمولات المستحقة.",
                "Commission Management",
                "Waive Commissions",
                "التنازل عن العمولات",
                "Entitlements",
                requiredFeature: "Entitlements.Commissions.Enabled"
            ),
            // ═══ TENANT STRIPE CONNECT SELF-SERVICE (2 permissions) ═══
            P(
                "tenant_stripe_connect",
                "view",
                "View own Stripe Connect account status and onboarding progress.",
                "عرض حالة حساب Stripe Connect الخاص وتقدم الإعداد.",
                "Tenant Stripe Connect",
                "View Own Connect Account",
                "عرض حساب Connect الخاص",
                "Entitlements",
                requiredFeature: "Entitlements.TenantStripeConnect.Enabled"
            ),
            P(
                "tenant_stripe_connect",
                "manage",
                "Manage own Stripe Connect account: onboard, refresh onboarding link, and access the Express dashboard.",
                "إدارة حساب Stripe Connect الخاص: التسجيل وتحديث رابط الإعداد والوصول إلى لوحة تحكم Express.",
                "Tenant Stripe Connect",
                "Manage Own Connect Account",
                "إدارة حساب Connect الخاص",
                "Entitlements",
                requiredFeature: "Entitlements.TenantStripeConnect.Enabled"
            ),
            // ═══ REVENUE ANALYTICS (3 permissions) ═══
            P(
                "revenue_analytics",
                "view",
                "View revenue analytics: MRR movement, cohort retention, LTV, and forecast dashboards.",
                "عرض تحليلات الإيرادات: حركة الإيرادات الشهرية والاحتفاظ بالمجموعات والقيمة الدائمة ولوحات التوقعات.",
                "Revenue Analytics",
                "View Analytics",
                "عرض التحليلات",
                "Entitlements",
                requiredFeature: "Entitlements.Analytics.Enabled"
            ),
            P(
                "revenue_analytics",
                "view_health",
                "View tenant health scores, risk levels, and activity signals.",
                "عرض درجات صحة المستأجرين ومستويات المخاطر وإشارات النشاط.",
                "Revenue Analytics",
                "View Tenant Health",
                "عرض صحة المستأجرين",
                "Entitlements",
                requiredFeature: "Entitlements.Analytics.Enabled"
            ),
            P(
                "revenue_analytics",
                "manage_reports",
                "Configure scheduled analytics report preferences and export data.",
                "تكوين تفضيلات التقارير التحليلية المجدولة وتصدير البيانات.",
                "Revenue Analytics",
                "Manage Analytics Reports",
                "إدارة تقارير التحليلات",
                "Entitlements",
                requiredFeature: "Entitlements.Analytics.Enabled"
            ),
            // ═══ TENANT PAYMENT GATEWAYS (Tier 2 — tenant self-service gateway config) ═══
            P(
                "tenant_payment_gateways",
                "view",
                "View own payment gateway configurations and connection status.",
                "عرض تكوينات بوابات الدفع الخاصة وحالة الاتصال.",
                "Tenant Payment Gateways",
                "View Payment Gateways",
                "عرض بوابات الدفع",
                "Entitlements",
                requiredFeature: "Entitlements.TenantGateways.Enabled"
            ),
            P(
                "tenant_payment_gateways",
                "configure",
                "Add or update payment gateway credentials (Stripe, PayPal, Paymob) for own tenant.",
                "إضافة أو تحديث بيانات اعتماد بوابة الدفع (Stripe, PayPal, Paymob) للمستأجر الخاص.",
                "Tenant Payment Gateways",
                "Configure Gateway",
                "تكوين بوابة الدفع",
                "Entitlements",
                requiredFeature: "Entitlements.TenantGateways.Enabled"
            ),
            P(
                "tenant_payment_gateways",
                "verify",
                "Test and verify payment gateway connection with live API calls.",
                "اختبار والتحقق من اتصال بوابة الدفع عبر استدعاءات API المباشرة.",
                "Tenant Payment Gateways",
                "Verify Gateway",
                "التحقق من بوابة الدفع",
                "Entitlements",
                requiredFeature: "Entitlements.TenantGateways.Enabled"
            ),
            P(
                "tenant_payment_gateways",
                "remove",
                "Remove a configured payment gateway and its encrypted credentials from own tenant.",
                "إزالة بوابة دفع مكونة وبياناتها المشفرة من المستأجر الخاص.",
                "Tenant Payment Gateways",
                "Remove Gateway",
                "إزالة بوابة الدفع",
                "Entitlements",
                requiredFeature: "Entitlements.TenantGateways.Enabled"
            ),
            // ═══ PLATFORM STRIPE DASHBOARD (system admins only — 1 permission) ═══
            P(
                "platform_stripe",
                "view",
                "View the platform Stripe account dashboard (balances, transactions, payouts, and Connect summary).",
                "عرض لوحة تحكم حساب Stripe الخاص بالمنصة (الأرصدة والمعاملات والتحويلات وملخص Connect).",
                "Platform Stripe",
                "View Platform Stripe Dashboard",
                "عرض لوحة تحكم Stripe للمنصة",
                "Entitlements",
                requiredFeature: "Entitlements.StripeConnect.Enabled"
            ),
            // ═══ COMPLIANCE MODULE PERMISSIONS ═══

            // ── Compliance Dashboard ──
            P(
                "compliance_dashboard",
                "view",
                "View the compliance overview dashboard with metrics and status.",
                "عرض لوحة الامتثال العامة بمقاييس الحالة.",
                "Compliance",
                "View Compliance Dashboard",
                "عرض لوحة الامتثال",
                "Compliance",
                requiredFeature: "Compliance.Enabled"
            ),
            P(
                "compliance_dashboard",
                "export",
                "Export compliance data and reports from the dashboard.",
                "تصدير بيانات الامتثال والتقارير من لوحة التحكم.",
                "Compliance",
                "Export Compliance Data",
                "تصدير بيانات الامتثال",
                "Compliance",
                requiredFeature: "Compliance.Reports.Enabled"
            ),

            // ── Regulation Profiles ──
            P(
                "compliance_regulations",
                "view",
                "View regulation profiles (GDPR, CCPA, HIPAA, etc.).",
                "عرض ملفات اللوائح (GDPR، CCPA، HIPAA وغيرها).",
                "Compliance",
                "View Regulation Profiles",
                "عرض ملفات اللوائح",
                "Compliance",
                requiredFeature: "Compliance.Enabled"
            ),

            // ── Consent Management ──
            P(
                "compliance_consent",
                "view",
                "View consent records and consent audit history.",
                "عرض سجلات الموافقة وسجل التدقيق.",
                "Compliance",
                "View Consent Records",
                "عرض سجلات الموافقة",
                "Compliance",
                requiredFeature: "Compliance.ConsentManagement.Enabled"
            ),
            P(
                "compliance_consent",
                "manage",
                "Create and manage consent records and privacy settings.",
                "إنشاء وإدارة سجلات الموافقة وإعدادات الخصوصية.",
                "Compliance",
                "Manage Consent",
                "إدارة الموافقة",
                "Compliance",
                requiredFeature: "Compliance.ConsentManagement.Enabled"
            ),
            P(
                "compliance_consent",
                "view_analytics",
                "View consent analytics, opt-in rates, and trends.",
                "عرض تحليلات الموافقة ومعدلات الاشتراك والاتجاهات.",
                "Compliance",
                "View Consent Analytics",
                "عرض تحليلات الموافقة",
                "Compliance",
                requiredFeature: "Compliance.ConsentManagement.Enabled"
            ),

            // ── Data Subject Requests (DSR) ──
            P(
                "compliance_dsr",
                "view",
                "View data subject requests and their current status.",
                "عرض طلبات أصحاب البيانات وحالتها الحالية.",
                "Compliance",
                "View Data Subject Requests",
                "عرض طلبات أصحاب البيانات",
                "Compliance",
                requiredFeature: "Compliance.Dsr.Enabled"
            ),
            P(
                "compliance_dsr",
                "create",
                "Submit new data subject access/erasure/portability requests.",
                "تقديم طلبات جديدة للوصول إلى البيانات أو محوها أو نقلها.",
                "Compliance",
                "Submit Data Subject Request",
                "تقديم طلب صاحب البيانات",
                "Compliance",
                requiredFeature: "Compliance.Dsr.Enabled"
            ),
            P(
                "compliance_dsr",
                "review",
                "Review and approve/reject data subject requests.",
                "مراجعة طلبات أصحاب البيانات والموافقة عليها أو رفضها.",
                "Compliance",
                "Review Data Subject Requests",
                "مراجعة طلبات أصحاب البيانات",
                "Compliance",
                requiredFeature: "Compliance.Dsr.Enabled"
            ),
            P(
                "compliance_dsr",
                "execute",
                "Execute approved DSRs — trigger data erasure or export operations.",
                "تنفيذ طلبات DSR المعتمدة — تشغيل عمليات محو البيانات أو تصديرها.",
                "Compliance",
                "Execute Data Subject Request",
                "تنفيذ طلب صاحب البيانات",
                "Compliance",
                requiredFeature: "Compliance.Dsr.Enabled"
            ),
            P(
                "compliance_dsr",
                "cancel",
                "Cancel pending data subject requests.",
                "إلغاء طلبات أصحاب البيانات المعلقة.",
                "Compliance",
                "Cancel Data Subject Request",
                "إلغاء طلب صاحب البيانات",
                "Compliance",
                requiredFeature: "Compliance.Dsr.Enabled"
            ),

            // ── Retention Policies ──
            P(
                "compliance_retention",
                "view",
                "View data retention policies and execution history.",
                "عرض سياسات الاحتفاظ بالبيانات وسجل التنفيذ.",
                "Compliance",
                "View Retention Policies",
                "عرض سياسات الاحتفاظ بالبيانات",
                "Compliance",
                requiredFeature: "Compliance.Retention.Enabled"
            ),
            P(
                "compliance_retention",
                "manage",
                "Create and manage data retention policies.",
                "إنشاء وإدارة سياسات الاحتفاظ بالبيانات.",
                "Compliance",
                "Manage Retention Policies",
                "إدارة سياسات الاحتفاظ بالبيانات",
                "Compliance",
                requiredFeature: "Compliance.Retention.Enabled"
            ),

            // ── Data Inventory ──
            P(
                "compliance_data_inventory",
                "view",
                "View data inventory — categories of personal data processed.",
                "عرض مخزون البيانات — فئات البيانات الشخصية المعالجة.",
                "Compliance",
                "View Data Inventory",
                "عرض مخزون البيانات",
                "Compliance",
                requiredFeature: "Compliance.DataInventory.Enabled"
            ),
            P(
                "compliance_data_inventory",
                "manage",
                "Create and manage data inventory categories.",
                "إنشاء وإدارة فئات مخزون البيانات.",
                "Compliance",
                "Manage Data Inventory",
                "إدارة مخزون البيانات",
                "Compliance",
                requiredFeature: "Compliance.DataInventory.Enabled"
            ),

            // ── Regulations ──
            P(
                "compliance_regulations",
                "view",
                "View compliance regulations and consent purposes.",
                "عرض لوائح الامتثال وأغراض الموافقة.",
                "Compliance",
                "View Regulations",
                "عرض اللوائح",
                "Compliance",
                requiredFeature: "Compliance.Regulations.Enabled"
            ),
            P(
                "compliance_regulations",
                "manage",
                "Create and manage compliance regulations and consent purposes.",
                "إنشاء وإدارة لوائح الامتثال وأغراض الموافقة.",
                "Compliance",
                "Manage Regulations",
                "إدارة اللوائح",
                "Compliance",
                requiredFeature: "Compliance.Regulations.Enabled"
            ),

            // ── Compliance Reports ──
            P(
                "compliance_reports",
                "view",
                "View compliance reports, audit exports, and regulatory summaries.",
                "عرض تقارير الامتثال وتصدير التدقيق والملخصات التنظيمية.",
                "Compliance",
                "View Compliance Reports",
                "عرض تقارير الامتثال",
                "Compliance",
                requiredFeature: "Compliance.Reports.Enabled"
            ),
            P(
                "compliance_reports",
                "generate",
                "Generate and download compliance reports on demand.",
                "إنشاء وتنزيل تقارير الامتثال عند الطلب.",
                "Compliance",
                "Generate Compliance Reports",
                "إنشاء تقارير الامتثال",
                "Compliance",
                requiredFeature: "Compliance.Reports.Enabled"
            ),
        };

    // ── Helper ──
    private static PermissionDef P(
        string resource,
        string action,
        string descEn,
        string descAr,
        string category,
        string nameEn,
        string nameAr,
        string requiredModule = "Identity",
        string? requiredFeature = null
    ) =>
        new(
            resource,
            action,
            descEn,
            descAr,
            category,
            nameEn,
            nameAr,
            requiredModule,
            requiredFeature
        );
}

/// <summary>
/// Immutable definition of a permission — used as the source of truth for syncing.
/// </summary>
public sealed record PermissionDef(
    string Resource,
    string Action,
    string DescriptionEn,
    string DescriptionAr,
    string Category,
    string NameEn,
    string NameAr,
    string RequiredModule = "Identity",
    string? RequiredFeature = null
);
