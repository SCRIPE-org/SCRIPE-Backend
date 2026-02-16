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
            // ═══ ADMIN MANAGEMENT (9 permissions) ═══
            P(
                "admins",
                "view",
                "View the list of system administrators and their basic information.",
                "عرض قائمة مشرفي النظام ومعلوماتهم الأساسية.",
                "Admin Management",
                "View Admins",
                "عرض المشرفين"
            ),
            P(
                "admins",
                "view_details",
                "View detailed profile, activity logs, and specific settings of an administrator.",
                "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمشرف.",
                "Admin Management",
                "View Admin Details",
                "عرض تفاصيل المشرف"
            ),
            P(
                "admins",
                "create",
                "Create new administrator accounts and assign initial roles.",
                "إنشاء حسابات مشرفين جديدة وتعيين الأدوار الأولية لهم.",
                "Admin Management",
                "Create Admin",
                "إنشاء مشرف"
            ),
            P(
                "admins",
                "update",
                "Modify existing administrator details, including contact info and status.",
                "تعديل تفاصيل المشرفين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                "Admin Management",
                "Update Admin",
                "تعديل المشرف"
            ),
            P(
                "admins",
                "delete",
                "Permanently remove an administrator account from the system.",
                "حذف حساب مشرف نهائياً من النظام.",
                "Admin Management",
                "Delete Admin",
                "حذف المشرف"
            ),
            P(
                "admins",
                "assign_roles",
                "Grant or revoke roles for an administrator, effectively changing their permissions.",
                "منح أو سحب الأدوار من المشرف، مما يغير صلاحياته بشكل فعال.",
                "Admin Management",
                "Assign Roles",
                "تعيين الأدوار"
            ),
            P(
                "admins",
                "reset_password",
                "Reset the password for an administrator account.",
                "إعادة تعيين كلمة المرور لحساب المشرف.",
                "Admin Management",
                "Reset Password",
                "إعادة تعيين كلمة المرور"
            ),
            P(
                "admins",
                "block",
                "Block or suspend an administrator account temporarily.",
                "حظر أو تعليق حساب المشرف مؤقتاً.",
                "Admin Management",
                "Block Admin",
                "حظر المشرف"
            ),
            P(
                "admins",
                "transfer",
                "Transfer admin ownership or reassign a super admin to a different tenant.",
                "نقل ملكية المشرف أو إعادة تعيين المشرف الأعلى لمستأجر آخر.",
                "Admin Management",
                "Transfer Admin",
                "نقل المشرف"
            ),
            // ═══ ROLE MANAGEMENT (4 permissions) ═══
            P(
                "roles",
                "view",
                "View the list of roles and their assigned permissions.",
                "عرض قائمة الأدوار والصلاحيات المعينة لها.",
                "Role Management",
                "View Roles",
                "عرض الأدوار"
            ),
            P(
                "roles",
                "create",
                "Create new roles with specific permission sets.",
                "إنشاء أدوار جديدة بمجموعات صلاحيات محددة.",
                "Role Management",
                "Create Role",
                "إنشاء دور"
            ),
            P(
                "roles",
                "update",
                "Modify existing roles (name, permissions, priority).",
                "تعديل الأدوار الحالية (الاسم، الصلاحيات، الأولوية).",
                "Role Management",
                "Update Role",
                "تعديل دور"
            ),
            P(
                "roles",
                "delete",
                "Delete a role (unless it's a system or non-deletable role).",
                "حذف دور (ما لم يكن دور نظام أو غير قابل للحذف).",
                "Role Management",
                "Delete Role",
                "حذف دور"
            ),
            // ═══ PERMISSION MANAGEMENT (1 permission) ═══
            P(
                "permissions",
                "view",
                "View all available permissions and their categories.",
                "عرض جميع الصلاحيات المتاحة وفئاتها.",
                "Permission Management",
                "View Permissions",
                "عرض الصلاحيات"
            ),
            // ═══ TENANT MANAGEMENT (6 permissions) ═══
            P(
                "tenants",
                "view",
                "View the list of tenants and their status.",
                "عرض قائمة المستأجرين وحالاتهم.",
                "Tenant Management",
                "View Tenants",
                "عرض المستأجرين"
            ),
            P(
                "tenants",
                "create",
                "Create new tenants and configure initial settings.",
                "إنشاء مستأجرين جدد وتكوين الإعدادات الأولية.",
                "Tenant Management",
                "Create Tenant",
                "إنشاء مستأجر"
            ),
            P(
                "tenants",
                "update",
                "Modify tenant details, branding, and configurations.",
                "تعديل تفاصيل المستأجر والعلامة التجارية والتكوينات.",
                "Tenant Management",
                "Update Tenant",
                "تعديل مستأجر"
            ),
            P(
                "tenants",
                "delete",
                "Delete a tenant (soft delete with all associated data).",
                "حذف مستأجر (حذف مؤقت مع جميع البيانات المرتبطة).",
                "Tenant Management",
                "Delete Tenant",
                "حذف مستأجر"
            ),
            P(
                "tenants",
                "view_hierarchy",
                "View the full tenant tree and parent-child relationships.",
                "عرض شجرة المستأجرين الكاملة والعلاقات بين الأصل والفرع.",
                "Tenant Management",
                "View Hierarchy",
                "عرض التسلسل الهرمي"
            ),
            P(
                "tenants",
                "manage_admins",
                "Add, remove, or reassign admins within a specific tenant.",
                "إضافة أو إزالة أو إعادة تعيين المشرفين ضمن مستأجر معين.",
                "Tenant Management",
                "Manage Tenant Admins",
                "إدارة مشرفي المستأجر"
            ),
            // ═══ MENU MANAGEMENT (4 permissions) ═══
            P(
                "menus",
                "view",
                "View the system menu structure and all menu items.",
                "عرض هيكل قائمة النظام وجميع عناصر القائمة.",
                "Menu Management",
                "View Menus",
                "عرض القوائم"
            ),
            P(
                "menus",
                "create",
                "Add new menu items to the navigation structure.",
                "إضافة عناصر قائمة جديدة إلى هيكل التنقل.",
                "Menu Management",
                "Create Menu Item",
                "إنشاء عنصر قائمة"
            ),
            P(
                "menus",
                "update",
                "Edit existing menu items (name, icon, order, route).",
                "تعديل عناصر القائمة الحالية (الاسم، الأيقونة، الترتيب، المسار).",
                "Menu Management",
                "Update Menu Item",
                "تعديل عنصر قائمة"
            ),
            P(
                "menus",
                "delete",
                "Remove menu items from the navigation.",
                "إزالة عناصر القائمة من التنقل.",
                "Menu Management",
                "Delete Menu Item",
                "حذف عنصر قائمة"
            ),
            // ═══ DASHBOARD & ANALYTICS (5 permissions) ═══
            P(
                "dashboard",
                "view",
                "Access the main dashboard with summary statistics.",
                "الوصول إلى لوحة التحكم الرئيسية مع الإحصائيات الملخصة.",
                "Dashboard",
                "View Dashboard",
                "عرض لوحة التحكم"
            ),
            P(
                "analytics",
                "view",
                "View analytics reports and data visualizations.",
                "عرض تقارير التحليلات وتصورات البيانات.",
                "Analytics",
                "View Analytics",
                "عرض التحليلات"
            ),
            P(
                "analytics",
                "view_children",
                "View analytics for descendant tenants in the hierarchy.",
                "عرض تحليلات المستأجرين الفرعيين في التسلسل الهرمي.",
                "Analytics",
                "View Children Analytics",
                "عرض تحليلات الأبناء"
            ),
            P(
                "analytics",
                "export",
                "Export analytics data as CSV, Excel, or PDF reports.",
                "تصدير بيانات التحليلات كتقارير CSV أو Excel أو PDF.",
                "Analytics",
                "Export Analytics",
                "تصدير التحليلات"
            ),
            // ═══ AUDIT & SECURITY (2 permissions) ═══
            P(
                "audit",
                "view",
                "View audit logs, including user actions and system events.",
                "عرض سجلات التدقيق، بما في ذلك إجراءات المستخدمين وأحداث النظام.",
                "Audit & Security",
                "View Audit Logs",
                "عرض سجلات التدقيق"
            ),
            P(
                "security",
                "view",
                "View security events, login attempts, and suspicious activities.",
                "عرض أحداث الأمان ومحاولات تسجيل الدخول والأنشطة المشبوهة.",
                "Audit & Security",
                "View Security",
                "عرض الأمان"
            ),
            // ═══ SYSTEM MANAGEMENT (2 permissions) ═══
            P(
                "system",
                "impersonate",
                "Gain emergency access to the system as a super administrator.",
                "الحصول على وصول طارئ للنظام بصفتك مدير النظام الاعلى.",
                "System Management",
                "System Impersonation",
                "انتحال صفة النظام"
            ),
            P(
                "system",
                "manage_settings",
                "Configure global system parameters (SMTP, Security, etc.).",
                "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                "System Management",
                "System Settings",
                "إعدادات النظام"
            ),
            // ═══ TENANT SETTINGS (2 permissions) ═══
            P(
                "tenant_settings",
                "view",
                "View configuration settings for your own tenant.",
                "عرض إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "View Tenant Settings",
                "عرض إعدادات المستأجر"
            ),
            P(
                "tenant_settings",
                "update",
                "Modify configuration settings for your own tenant.",
                "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "Update Tenant Settings",
                "تعديل إعدادات المستأجر"
            ),
            // ═══ RECYCLE BIN (2 permissions) ═══
            P(
                "recycle_bin",
                "view",
                "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                "Recycle Bin",
                "View Recycle Bin",
                "عرض سلة المحذوفات"
            ),
            P(
                "recycle_bin",
                "restore",
                "Restore soft-deleted items from the recycle bin back to active state.",
                "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                "Recycle Bin",
                "Restore Deleted Items",
                "استعادة العناصر المحذوفة"
            ),
            // ═══ NOTIFICATION MANAGEMENT (4 permissions) ═══
            P(
                "notifications",
                "view",
                "View notifications and unread count.",
                "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                "Notification Management",
                "View Notifications",
                "عرض الإشعارات"
            ),
            P(
                "notifications",
                "create",
                "Send notifications to users or groups.",
                "إرسال إشعارات للمستخدمين أو المجموعات.",
                "Notification Management",
                "Send Notifications",
                "إرسال الإشعارات"
            ),
            P(
                "notifications",
                "update",
                "Mark notifications as read and update preferences.",
                "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                "Notification Management",
                "Update Notifications",
                "تحديث الإشعارات"
            ),
            P(
                "notifications",
                "delete",
                "Delete notifications permanently.",
                "حذف الإشعارات نهائياً.",
                "Notification Management",
                "Delete Notifications",
                "حذف الإشعارات"
            ),
            // ═══ MESSAGE TEMPLATES (4 permissions) ═══
            P(
                "message-templates",
                "view",
                "View email/SMS message templates.",
                "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                "Messaging",
                "View Templates",
                "عرض القوالب"
            ),
            P(
                "message-templates",
                "create",
                "Create new message templates.",
                "إنشاء قوالب رسائل جديدة.",
                "Messaging",
                "Create Template",
                "إنشاء قالب"
            ),
            P(
                "message-templates",
                "update",
                "Modify existing message templates.",
                "تعديل قوالب الرسائل الحالية.",
                "Messaging",
                "Update Template",
                "تعديل قالب"
            ),
            P(
                "message-templates",
                "delete",
                "Delete message templates.",
                "حذف قوالب الرسائل.",
                "Messaging",
                "Delete Template",
                "حذف قالب"
            ),
            // ═══ MANUAL EMAILS (2 permissions) ═══
            P(
                "emails",
                "view",
                "View sent email history and search recipients.",
                "عرض سجل البريد المرسل والبحث عن المستلمين.",
                "Messaging",
                "View Emails",
                "عرض الرسائل"
            ),
            P(
                "emails",
                "create",
                "Compose and send manual emails to admins or users.",
                "تأليف وإرسال رسائل بريد إلكتروني يدويًا للمشرفين أو المستخدمين.",
                "Messaging",
                "Send Email",
                "إرسال بريد إلكتروني"
            ),
            // ═══ NAZEHS MANAGEMENT (4 permissions) ═══
            P(
                "nazehs",
                "view",
                "View the list of nazehs and their basic information.",
                "عرض قائمة Nazehs ومعلوماتهم الأساسية.",
                "Nazehs Management",
                "View Nazehs",
                "عرض Nazehs"
            ),
            P(
                "nazehs",
                "create",
                "Create new nazehs records.",
                "إنشاء سجلات Nazehs جديدة.",
                "Nazehs Management",
                "Create Nazehs",
                "إنشاء Nazehs"
            ),
            P(
                "nazehs",
                "update",
                "Modify existing nazehs details.",
                "تعديل تفاصيل Nazehs الحالي.",
                "Nazehs Management",
                "Update Nazehs",
                "تعديل Nazehs"
            ),
            P(
                "nazehs",
                "delete",
                "Delete a nazehs record (soft delete).",
                "حذف سجل Nazehs (حذف مؤقت).",
                "Nazehs Management",
                "Delete Nazehs",
                "حذف Nazehs"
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
        string nameAr
    ) => new(resource, action, descEn, descAr, category, nameEn, nameAr);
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
    string NameAr
);
