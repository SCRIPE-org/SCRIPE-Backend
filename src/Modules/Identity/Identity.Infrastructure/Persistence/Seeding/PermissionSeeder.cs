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
            // ═══ COMPLIANCE — RETENTION POLICIES (2 permissions) ═══
            P(
                "compliance",
                "retention.view",
                "View data retention policies and enforcement history.",
                "عرض سياسات الاحتفاظ بالبيانات وسجل التنفيذ.",
                "Compliance",
                "View Retention Policies",
                "عرض سياسات الاحتفاظ",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            P(
                "compliance",
                "retention.manage",
                "Create, update, and delete data retention policies.",
                "إنشاء وتعديل وحذف سياسات الاحتفاظ بالبيانات.",
                "Compliance",
                "Manage Retention Policies",
                "إدارة سياسات الاحتفاظ",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            // ═══ COMPLIANCE — DATA SUBJECT REQUESTS (2 permissions) ═══
            P(
                "compliance",
                "dsr.view",
                "View data subject requests (GDPR Article 17/20) and their status.",
                "عرض طلبات أصحاب البيانات (المادة 17/20 من GDPR) وحالتها.",
                "Compliance",
                "View DSR Requests",
                "عرض طلبات أصحاب البيانات",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            P(
                "compliance",
                "dsr.manage",
                "Submit, approve, reject, and execute data subject requests.",
                "تقديم واعتماد ورفض وتنفيذ طلبات أصحاب البيانات.",
                "Compliance",
                "Manage DSR Requests",
                "إدارة طلبات أصحاب البيانات",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            // ═══ COMPLIANCE — CONSENT (1 permission) ═══
            P(
                "compliance",
                "consent.view",
                "View consent records, grant/withdrawal history, and current consent status.",
                "عرض سجلات الموافقة وتاريخ المنح/السحب وحالة الموافقة الحالية.",
                "Compliance",
                "View Consent Log",
                "عرض سجل الموافقة",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            // ═══ COMPLIANCE — DPA (2 permissions) ═══
            P(
                "compliance",
                "dpa.view",
                "View Data Processing Agreements and their acceptance status.",
                "عرض اتفاقيات معالجة البيانات وحالة القبول.",
                "Compliance",
                "View DPAs",
                "عرض اتفاقيات معالجة البيانات",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            P(
                "compliance",
                "dpa.manage",
                "Create, publish, and manage Data Processing Agreements. Accept DPAs on behalf of tenants.",
                "إنشاء ونشر وإدارة اتفاقيات معالجة البيانات. قبول الاتفاقيات نيابة عن المستأجرين.",
                "Compliance",
                "Manage DPAs",
                "إدارة اتفاقيات معالجة البيانات",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            // ═══ COMPLIANCE — EVIDENCE (1 permission) ═══
            P(
                "compliance",
                "evidence.export",
                "Generate and download compliance evidence packages (SOC 2, ISO 27001, GDPR, HIPAA, PCI-DSS, SOX).",
                "إنشاء وتنزيل حزم أدلة الامتثال (SOC 2، ISO 27001، GDPR، HIPAA، PCI-DSS، SOX).",
                "Compliance",
                "Export Evidence Packages",
                "تصدير حزم الأدلة",
                requiredFeature: "Identity.Compliance.Enabled"
            ),
            // ═══ SECURITY HARDENING — IP POLICIES (2 permissions) ═══
            P(
                "security",
                "ip_policies.view",
                "View IP access control policies (allow/block rules, CIDR ranges, country filters).",
                "عرض سياسات التحكم في الوصول عبر عناوين IP (قواعد السماح/الحظر، نطاقات CIDR، فلاتر الدول).",
                "Security Hardening",
                "View IP Policies",
                "عرض سياسات IP",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),
            P(
                "security",
                "ip_policies.manage",
                "Create, update, and delete IP access control policies.",
                "إنشاء وتعديل وحذف سياسات التحكم في الوصول عبر عناوين IP.",
                "Security Hardening",
                "Manage IP Policies",
                "إدارة سياسات IP",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),
            // ═══ SECURITY HARDENING — EVENTS (1 permission) ═══
            P(
                "security",
                "events.view",
                "View security events, threat timelines, and anomaly alerts.",
                "عرض أحداث الأمان والجداول الزمنية للتهديدات وتنبيهات الشذوذ.",
                "Security Hardening",
                "View Security Events",
                "عرض أحداث الأمان",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),
            // ═══ SECURITY HARDENING — GEO IP (1 permission) ═══
            P(
                "security",
                "geoip.view",
                "Resolve IP addresses to geographic locations using MaxMind GeoIP2.",
                "تحليل عناوين IP إلى مواقع جغرافية باستخدام MaxMind GeoIP2.",
                "Security Hardening",
                "GeoIP Lookup",
                "البحث الجغرافي لـ IP",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),
            // ═══ SECURITY HARDENING — SIEM (1 permission) ═══
            P(
                "security",
                "siem.view",
                "View SIEM export status, queue health, and integration metrics.",
                "عرض حالة تصدير SIEM وصحة قائمة الانتظار ومقاييس التكامل.",
                "Security Hardening",
                "View SIEM Status",
                "عرض حالة SIEM",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),
            // ═══ SECURITY HARDENING — ANOMALY (1 permission) ═══
            P(
                "security",
                "anomaly.view",
                "View anomaly detection configuration, scoring thresholds, and recent alerts.",
                "عرض تكوين كشف الشذوذ وعتبات التسجيل والتنبيهات الأخيرة.",
                "Security Hardening",
                "View Anomaly Detection",
                "عرض كشف الشذوذ",
                requiredFeature: "Identity.SecurityHardening.Enabled"
            ),

            // ═══════════════════════════════════════════════════════════════
            //  PHASE 4 — ECOSYSTEM & SCALE PERMISSIONS
            // ═══════════════════════════════════════════════════════════════

            // ═══ PLUGINS (4 permissions) ═══
            P(
                "plugins",
                "view",
                "View installed plugins and marketplace.",
                "عرض الإضافات المثبتة والسوق.",
                "Ecosystem",
                "View Plugins",
                "عرض الإضافات",
                requiredFeature: "Ecosystem.Plugins.Enabled"
            ),
            P(
                "plugins",
                "install",
                "Install new plugins from the marketplace.",
                "تثبيت إضافات جديدة من السوق.",
                "Ecosystem",
                "Install Plugins",
                "تثبيت الإضافات",
                requiredFeature: "Ecosystem.Plugins.Enabled"
            ),
            P(
                "plugins",
                "configure",
                "Configure installed plugin settings.",
                "تهيئة إعدادات الإضافات المثبتة.",
                "Ecosystem",
                "Configure Plugins",
                "تهيئة الإضافات",
                requiredFeature: "Ecosystem.Plugins.Enabled"
            ),
            P(
                "plugins",
                "uninstall",
                "Uninstall plugins and remove their data.",
                "إزالة الإضافات وحذف بياناتها.",
                "Ecosystem",
                "Uninstall Plugins",
                "إزالة الإضافات",
                requiredFeature: "Ecosystem.Plugins.Enabled"
            ),

            // ═══ INTEGRATIONS (4 permissions) ═══
            P(
                "integrations",
                "view",
                "View configured integrations and sync logs.",
                "عرض التكاملات المكونة وسجلات المزامنة.",
                "Ecosystem",
                "View Integrations",
                "عرض التكاملات",
                requiredFeature: "Ecosystem.Integrations.Enabled"
            ),
            P(
                "integrations",
                "create",
                "Create new integration connections.",
                "إنشاء اتصالات تكامل جديدة.",
                "Ecosystem",
                "Create Integrations",
                "إنشاء التكاملات",
                requiredFeature: "Ecosystem.Integrations.Enabled"
            ),
            P(
                "integrations",
                "update",
                "Update integration configuration and triggers.",
                "تحديث تهيئة التكامل والمحفزات.",
                "Ecosystem",
                "Update Integrations",
                "تحديث التكاملات",
                requiredFeature: "Ecosystem.Integrations.Enabled"
            ),
            P(
                "integrations",
                "delete",
                "Delete integration connections.",
                "حذف اتصالات التكامل.",
                "Ecosystem",
                "Delete Integrations",
                "حذف التكاملات",
                requiredFeature: "Ecosystem.Integrations.Enabled"
            ),

            // ═══ TEMPLATES (4 permissions) ═══
            P(
                "templates",
                "view",
                "Browse project templates in the gallery.",
                "تصفح قوالب المشاريع في المعرض.",
                "Ecosystem",
                "View Templates",
                "عرض القوالب",
                requiredFeature: "Ecosystem.Templates.Enabled"
            ),
            P(
                "templates",
                "create",
                "Create new project templates.",
                "إنشاء قوالب مشاريع جديدة.",
                "Ecosystem",
                "Create Templates",
                "إنشاء القوالب",
                requiredFeature: "Ecosystem.Templates.Enabled"
            ),
            P(
                "templates",
                "update",
                "Update existing project templates.",
                "تحديث قوالب المشاريع الحالية.",
                "Ecosystem",
                "Update Templates",
                "تحديث القوالب",
                requiredFeature: "Ecosystem.Templates.Enabled"
            ),
            P(
                "templates",
                "delete",
                "Delete project templates.",
                "حذف قوالب المشاريع.",
                "Ecosystem",
                "Delete Templates",
                "حذف القوالب",
                requiredFeature: "Ecosystem.Templates.Enabled"
            ),

            // ═══ WORKFLOWS (5 permissions) ═══
            P(
                "workflows",
                "view",
                "View workflow definitions and running instances.",
                "عرض تعريفات مسارات العمل والمثيلات الجارية.",
                "Ecosystem",
                "View Workflows",
                "عرض مسارات العمل",
                requiredFeature: "Ecosystem.Workflows.Enabled"
            ),
            P(
                "workflows",
                "create",
                "Create new workflow definitions.",
                "إنشاء تعريفات مسارات عمل جديدة.",
                "Ecosystem",
                "Create Workflows",
                "إنشاء مسارات العمل",
                requiredFeature: "Ecosystem.Workflows.Enabled"
            ),
            P(
                "workflows",
                "update",
                "Update workflow definitions and step configurations.",
                "تحديث تعريفات مسارات العمل وتهيئة الخطوات.",
                "Ecosystem",
                "Update Workflows",
                "تحديث مسارات العمل",
                requiredFeature: "Ecosystem.Workflows.Enabled"
            ),
            P(
                "workflows",
                "delete",
                "Delete workflow definitions.",
                "حذف تعريفات مسارات العمل.",
                "Ecosystem",
                "Delete Workflows",
                "حذف مسارات العمل",
                requiredFeature: "Ecosystem.Workflows.Enabled"
            ),
            P(
                "workflows",
                "approve",
                "Approve or reject workflow approval steps.",
                "الموافقة على أو رفض خطوات الموافقة في مسارات العمل.",
                "Ecosystem",
                "Approve Workflows",
                "الموافقة على مسارات العمل",
                requiredFeature: "Ecosystem.Workflows.Enabled"
            ),

            // ═══ REPORTS (5 permissions) ═══
            P(
                "reports",
                "view",
                "View saved reports and execution history.",
                "عرض التقارير المحفوظة وسجل التنفيذ.",
                "Ecosystem",
                "View Reports",
                "عرض التقارير",
                requiredFeature: "Ecosystem.Reports.Enabled"
            ),
            P(
                "reports",
                "create",
                "Create new report definitions.",
                "إنشاء تعريفات تقارير جديدة.",
                "Ecosystem",
                "Create Reports",
                "إنشاء التقارير",
                requiredFeature: "Ecosystem.Reports.Enabled"
            ),
            P(
                "reports",
                "update",
                "Update report definitions and schedules.",
                "تحديث تعريفات التقارير والجداول الزمنية.",
                "Ecosystem",
                "Update Reports",
                "تحديث التقارير",
                requiredFeature: "Ecosystem.Reports.Enabled"
            ),
            P(
                "reports",
                "delete",
                "Delete saved reports.",
                "حذف التقارير المحفوظة.",
                "Ecosystem",
                "Delete Reports",
                "حذف التقارير",
                requiredFeature: "Ecosystem.Reports.Enabled"
            ),
            P(
                "reports",
                "export",
                "Export report results as PDF, Excel, or CSV.",
                "تصدير نتائج التقارير كملفات PDF أو Excel أو CSV.",
                "Ecosystem",
                "Export Reports",
                "تصدير التقارير",
                requiredFeature: "Ecosystem.Reports.Enabled"
            ),

            // ═══ BULK OPERATIONS (4 permissions) ═══
            P(
                "bulk_operations",
                "view",
                "View bulk operation history and progress.",
                "عرض سجل العمليات المجمعة والتقدم.",
                "Ecosystem",
                "View Bulk Operations",
                "عرض العمليات المجمعة",
                requiredFeature: "Ecosystem.BulkOperations.Enabled"
            ),
            P(
                "bulk_operations",
                "import",
                "Start bulk import operations from CSV/Excel files.",
                "بدء عمليات الاستيراد المجمعة من ملفات CSV/Excel.",
                "Ecosystem",
                "Bulk Import",
                "الاستيراد المجمع",
                requiredFeature: "Ecosystem.BulkOperations.Enabled"
            ),
            P(
                "bulk_operations",
                "export",
                "Start bulk export operations to CSV/Excel files.",
                "بدء عمليات التصدير المجمعة إلى ملفات CSV/Excel.",
                "Ecosystem",
                "Bulk Export",
                "التصدير المجمع",
                requiredFeature: "Ecosystem.BulkOperations.Enabled"
            ),
            P(
                "bulk_operations",
                "cancel",
                "Cancel running bulk operations.",
                "إلغاء العمليات المجمعة الجارية.",
                "Ecosystem",
                "Cancel Bulk Operations",
                "إلغاء العمليات المجمعة",
                requiredFeature: "Ecosystem.BulkOperations.Enabled"
            ),

            // ═══ GRAPHQL (2 permissions) ═══
            P(
                "graphql",
                "query",
                "Execute GraphQL queries via the API gateway.",
                "تنفيذ استعلامات GraphQL عبر بوابة API.",
                "Ecosystem",
                "GraphQL Queries",
                "استعلامات GraphQL",
                requiredFeature: "Ecosystem.GraphQL.Enabled"
            ),
            P(
                "graphql",
                "mutation",
                "Execute GraphQL mutations via the API gateway.",
                "تنفيذ تحولات GraphQL عبر بوابة API.",
                "Ecosystem",
                "GraphQL Mutations",
                "تحولات GraphQL",
                requiredFeature: "Ecosystem.GraphQL.Enabled"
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

            // ═══ BILLING (2 permissions) ═══
            P(
                "billing",
                "view",
                "View billing configuration, revenue summary, and payment settings.",
                "عرض تكوين الفواتير وملخص الإيرادات وإعدادات الدفع.",
                "Billing & Payments",
                "View Billing",
                "عرض الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "billing",
                "update",
                "Update billing configuration, payment mode, and Stripe Connect onboarding.",
                "تحديث تكوين الفواتير ووضع الدفع وتأهيل Stripe Connect.",
                "Billing & Payments",
                "Update Billing",
                "تعديل الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),

            // ═══ INVOICES (2 permissions) ═══
            P(
                "invoices",
                "view",
                "View invoice list and details.",
                "عرض قائمة الفواتير وتفاصيلها.",
                "Billing & Payments",
                "View Invoices",
                "عرض الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),
            P(
                "invoices",
                "update",
                "Mark invoices as paid or void unpaid invoices.",
                "تحديد الفواتير كمدفوعة أو إلغاء الفواتير غير المدفوعة.",
                "Billing & Payments",
                "Manage Invoices",
                "إدارة الفواتير",
                "Entitlements",
                requiredFeature: "Entitlements.Billing.Enabled"
            ),

            // ═══ DEVELOPER PORTAL (2 permissions) ═══
            P(
                "developer",
                "view",
                "Access the developer portal — API overview, SDK examples, and health checks.",
                "الوصول إلى بوابة المطورين — نظرة عامة على API، أمثلة SDK، وفحوصات الحالة.",
                "Developer Portal",
                "View Developer Portal",
                "عرض بوابة المطورين",
                requiredFeature: "Ecosystem.DeveloperPortal.Enabled"
            ),
            P(
                "developer",
                "manage",
                "Test webhooks, manage API keys, and configure developer settings.",
                "اختبار الويب هوك، إدارة مفاتيح API، وتكوين إعدادات المطور.",
                "Developer Portal",
                "Manage Developer Portal",
                "إدارة بوابة المطورين",
                requiredFeature: "Ecosystem.DeveloperPortal.Enabled"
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
