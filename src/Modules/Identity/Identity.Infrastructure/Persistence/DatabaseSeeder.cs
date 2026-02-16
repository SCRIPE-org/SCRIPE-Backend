using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Database seeder for initial data
/// </summary>
public class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(IServiceProvider serviceProvider, ILogger<DatabaseSeeder> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        // Apply pending migrations
        await context.Database.MigrateAsync(cancellationToken);

        // Ensure guardian triggers exist (idempotent - uses CREATE OR REPLACE)
        await EnsureGuardianTriggersAsync(context, cancellationToken);

        // Seed System roles if not exists
        if (!await context.Roles.AnyAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", cancellationToken))
        {
            // Create system permissions with bilingual names (33 total)
            var permissions = new List<Permission>
            {
                // === ADMIN MANAGEMENT (9 permissions) ===
                CreatePermission(
                    "admins",
                    "view",
                    "View the list of system administrators and their basic information.",
                    "عرض قائمة مشرفي النظام ومعلوماتهم الأساسية.",
                    "Admin Management",
                    "View Admins",
                    "عرض المشرفين"
                ),
                CreatePermission(
                    "admins",
                    "view_details",
                    "View detailed profile, activity logs, and specific settings of an administrator.",
                    "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمشرف.",
                    "Admin Management",
                    "View Admin Details",
                    "عرض تفاصيل المشرف"
                ),
                CreatePermission(
                    "admins",
                    "create",
                    "Create new administrator accounts and assign initial roles.",
                    "إنشاء حسابات مشرفين جديدة وتعيين الأدوار الأولية لهم.",
                    "Admin Management",
                    "Create Admin",
                    "إنشاء مشرف"
                ),
                CreatePermission(
                    "admins",
                    "update",
                    "Modify existing administrator details, including contact info and status.",
                    "تعديل تفاصيل المشرفين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                    "Admin Management",
                    "Update Admin",
                    "تعديل المشرف"
                ),
                CreatePermission(
                    "admins",
                    "delete",
                    "Permanently remove an administrator account from the system.",
                    "حذف حساب مشرف نهائياً من النظام.",
                    "Admin Management",
                    "Delete Admin",
                    "حذف المشرف"
                ),
                CreatePermission(
                    "admins",
                    "assign_roles",
                    "Grant or revoke roles for an administrator, effectively changing their permissions.",
                    "منح أو سحب الأدوار من المشرف، مما يغير صلاحياته بشكل فعال.",
                    "Admin Management",
                    "Assign Roles",
                    "تعيين الأدوار"
                ),
                CreatePermission(
                    "admins",
                    "reset_password",
                    "Force a password reset for an administrator's account.",
                    "فرض إعادة تعيين كلمة المرور لحساب المشرف.",
                    "Admin Management",
                    "Reset Password",
                    "إعادة تعيين كلمة المرور"
                ),
                CreatePermission(
                    "admins",
                    "bulk_activate",
                    "Activate multiple administrator accounts simultaneously.",
                    "تفعيل حسابات مشرفين متعددة في وقت واحد.",
                    "Admin Management",
                    "Bulk Activate",
                    "تفعيل بالجملة"
                ),
                CreatePermission(
                    "admins",
                    "bulk_deactivate",
                    "Deactivate multiple administrator accounts simultaneously (suspend access).",
                    "إلغاء تفعيل حسابات مشرفين متعددة في وقت واحد (تعليق الوصول).",
                    "Admin Management",
                    "Bulk Deactivate",
                    "إلغاء التفعيل بالجملة"
                ),
                CreatePermission(
                    "admins",
                    "bulk_delete",
                    "Delete multiple administrator accounts simultaneously.",
                    "حذف حسابات مشرفين متعددة في وقت واحد.",
                    "Admin Management",
                    "Bulk Delete",
                    "حذف بالجملة"
                ),
                CreatePermission(
                    "admins",
                    "impersonate",
                    "Log in as another administrator to perform actions on their behalf.",
                    "تسجيل الدخول كمشرف آخر للقيام بإجراءات نيابة عنه.",
                    "Admin Management",
                    "Impersonate Admin",
                    "انتحال صفة مشرف"
                ),
                CreatePermission(
                    "admins",
                    "transfer",
                    "Move an administrator account from one tenant to another.",
                    "نقل حساب مشرف من مستأجر إلى آخر.",
                    "Admin Management",
                    "Transfer Admin",
                    "نقل مشرف"
                ),
                // === ROLE MANAGEMENT (6 permissions) ===
                CreatePermission(
                    "roles",
                    "view",
                    "View defined roles and their assigned permissions.",
                    "عرض الأدوار المعرفة والصلاحيات المخصصة لها.",
                    "Role Management",
                    "View Roles",
                    "عرض الأدوار"
                ),
                CreatePermission(
                    "roles",
                    "create",
                    "Define new roles and select their initial permission set.",
                    "تعريف أدوار جديدة وتحديد مجموعة الصلاحيات الأولية لها.",
                    "Role Management",
                    "Create Role",
                    "إنشاء دور"
                ),
                CreatePermission(
                    "roles",
                    "update",
                    "Modify existing roles, changing their name or description.",
                    "تعديل الأدوار الحالية، وتغيير أسمائها أو وصفها.",
                    "Role Management",
                    "Update Role",
                    "تعديل الدور"
                ),
                CreatePermission(
                    "roles",
                    "delete",
                    "Remove a role definition provided it is not assigned to active users.",
                    "حذف تعريف الدور بشرط عدم تعيينه لمستخدمين نشطين.",
                    "Role Management",
                    "Delete Role",
                    "حذف الدور"
                ),
                CreatePermission(
                    "roles",
                    "manage_permissions",
                    "Add or remove specific permissions from an existing role.",
                    "إضافة أو إزالة صلاحيات محددة من دور موجود.",
                    "Role Management",
                    "Manage Permissions",
                    "إدارة الصلاحيات"
                ),
                CreatePermission(
                    "roles",
                    "clone",
                    "Create a copy of an existing role to use as a template.",
                    "إنشاء نسخة من دور موجود لاستخدامه كقالب.",
                    "Role Management",
                    "Clone Role",
                    "نسخ دور"
                ),
                // === PERMISSION MANAGEMENT (1 permission - read only) ===
                CreatePermission(
                    "permissions",
                    "view",
                    "View the master list of all available system permissions.",
                    "عرض القائمة الرئيسية لجميع صلاحيات النظام المتاحة.",
                    "Permission Management",
                    "View Permissions",
                    "عرض الصلاحيات"
                ),
                // === TENANT MANAGEMENT (10 permissions) ===
                CreatePermission(
                    "tenants",
                    "view",
                    "View the hierarchy and list of tenants in the system.",
                    "عرض التسلسل الهرمي وقائمة المستأجرين في النظام.",
                    "Tenant Management",
                    "View Tenants",
                    "عرض المستأجرين"
                ),
                CreatePermission(
                    "tenants",
                    "view_details",
                    "View detailed information and statistics for a specific tenant.",
                    "عرض المعلومات التفصيلية والإحصائيات الخاصة بمستأجر معين.",
                    "Tenant Management",
                    "View Tenant Details",
                    "عرض تفاصيل المستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "view_subTenants",
                    "View the list of child/sub-tenants for a specific tenant.",
                    "عرض قائمة المستأجرين الفرعيين لمستأجر معين.",
                    "Tenant Management",
                    "View Sub-Tenants",
                    "عرض المستأجرين الفرعيين"
                ),
                CreatePermission(
                    "tenants",
                    "drill_down",
                    "Switch context to a child tenant (Enter Tenant World). Guard permission - no endpoint.",
                    "التبديل إلى سياق مستأجر فرعي (دخول عالم المستأجر). صلاحية حماية - بدون نقطة نهاية.",
                    "Tenant Management",
                    "Drill Down",
                    "الدخول للمستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "view_admins",
                    "View the list of administrators specific to a tenant.",
                    "عرض قائمة المشرفين الخاصين بمستأجر معين.",
                    "Tenant Management",
                    "View Tenant Admins",
                    "عرض مشرفي المستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "view_roles",
                    "View the roles defined specifically within a tenant.",
                    "عرض الأدوار المعرفة بشكل خاص داخل المستأجر.",
                    "Tenant Management",
                    "View Tenant Roles",
                    "عرض أدوار المستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "create",
                    "Provision a new tenant space within the system.",
                    "توفير مساحة مستأجر جديدة داخل النظام.",
                    "Tenant Management",
                    "Create Tenant",
                    "إنشاء مستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "update",
                    "Update tenant details, branding, or contact information.",
                    "تحديث تفاصيل المستأجر، العلامة التجارية، أو معلومات الاتصال.",
                    "Tenant Management",
                    "Update Tenant",
                    "تعديل المستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "delete",
                    "Permanently delete a tenant and all associated data.",
                    "حذف مستأجر وجميع البيانات المرتبطة به نهائياً.",
                    "Tenant Management",
                    "Delete Tenant",
                    "حذف المستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "cascade_delete",
                    "Delete a tenant along with all its descendant tenants, admins, roles, and users.",
                    "حذف مستأجر مع جميع المستأجرين الفرعيين والمسؤولين والأدوار والمستخدمين.",
                    "Tenant Management",
                    "Cascade Delete Tenant",
                    "حذف متتالي للمستأجر"
                ),
                CreatePermission(
                    "tenants",
                    "manage_quotas",
                    "Adjust limits on users, storage, or other resources for a tenant.",
                    "تعديل حدود المستخدمين، التخزين، أو الموارد الأخرى للمستأجر.",
                    "Tenant Management",
                    "Manage Quotas",
                    "إدارة الحصص"
                ),
                CreatePermission(
                    "tenants",
                    "manage_settings",
                    "Configure tenant-specific system settings and preferences.",
                    "تكوين إعدادات وتفضيلات النظام الخاصة بالمستأجر.",
                    "Tenant Management",
                    "Manage Settings",
                    "إدارة الإعدادات"
                ),
                // === MENU MANAGEMENT (5 permissions) ===
                CreatePermission(
                    "menus",
                    "view",
                    "View the navigation menu structure configuration.",
                    "عرض تكوين هيكل قائمة التنقل.",
                    "Menu Management",
                    "View Menus",
                    "عرض القوائم"
                ),
                CreatePermission(
                    "menus",
                    "create",
                    "Add new items to the system navigation menu.",
                    "إضافة عناصر جديدة إلى قائمة تنقل النظام.",
                    "Menu Management",
                    "Create Menu",
                    "إنشاء قائمة"
                ),
                CreatePermission(
                    "menus",
                    "update",
                    "Modify existing menu items, including labels and links.",
                    "تعديل عناصر القائمة الحالية، بما في ذلك التسميات والروابط.",
                    "Menu Management",
                    "Update Menu",
                    "تعديل القائمة"
                ),
                CreatePermission(
                    "menus",
                    "delete",
                    "Remove items from the system navigation menu.",
                    "إزالة عناصر من قائمة تنقل النظام.",
                    "Menu Management",
                    "Delete Menu",
                    "حذف القائمة"
                ),
                CreatePermission(
                    "menus",
                    "manage_links",
                    "Configure internal/external links associated with menu items.",
                    "تكوين الروابط الداخلية/الخارجية المرتبطة بعناصر القائمة.",
                    "Menu Management",
                    "Manage Link Pages",
                    "إدارة صفحات الروابط"
                ),
                CreatePermission(
                    "menus",
                    "customize",
                    "Customize personal menu layout, names, and visibility.",
                    "تخصيص تخطيط وأسماء ورؤية القائمة الشخصية.",
                    "Menu Management",
                    "Customize Own Menu",
                    "تخصيص القائمة الخاصة"
                ),
                CreatePermission(
                    "menus",
                    "customize_tenant",
                    "Customize menu layout for all users in the tenant.",
                    "تخصيص تخطيط القائمة لجميع مستخدمي المستأجر.",
                    "Menu Management",
                    "Customize Tenant Menu",
                    "تخصيص قائمة المستأجر"
                ),
                // === AUDIT MANAGEMENT (2 permissions) ===
                CreatePermission(
                    "audit",
                    "view",
                    "Access and search the system security and activity logs.",
                    "الوصول والبحث في سجلات أمان ونشاط النظام.",
                    "Audit Management",
                    "View Audit Logs",
                    "عرض سجلات التدقيق"
                ),
                CreatePermission(
                    "audit",
                    "export",
                    "Download audit logs for external compliance review.",
                    "تنزيل سجلات التدقيق للمراجعة الخارجية والامتثال.",
                    "Audit Management",
                    "Export Audit Logs",
                    "تصدير سجلات التدقيق"
                ),
                CreatePermission(
                    "audit",
                    "view_children",
                    "View audit logs for descendant tenants in the hierarchy.",
                    "عرض سجلات التدقيق للمستأجرين الفرعيين في التسلسل الهرمي.",
                    "Audit Management",
                    "View Children Audit",
                    "عرض تدقيق الأبناء"
                ),
                CreatePermission(
                    "audit",
                    "export_pdf",
                    "Export audit logs as formatted PDF reports.",
                    "تصدير سجلات التدقيق كتقارير PDF منسقة.",
                    "Audit Management",
                    "Export Audit PDF",
                    "تصدير تدقيق PDF"
                ),
                // === DASHBOARD (2 permissions) ===
                CreatePermission(
                    "dashboard",
                    "view",
                    "Access the system overview dashboard with KPI cards and charts.",
                    "الوصول إلى لوحة نظرة عامة على النظام مع بطاقات المؤشرات والرسوم البيانية.",
                    "Dashboard",
                    "View Dashboard",
                    "عرض لوحة التحكم"
                ),
                CreatePermission(
                    "dashboard",
                    "view_system",
                    "Access system-wide dashboard metrics across all tenants.",
                    "الوصول إلى مقاييس لوحة التحكم على مستوى النظام عبر جميع المستأجرين.",
                    "Dashboard",
                    "View System Dashboard",
                    "عرض لوحة التحكم الشاملة"
                ),
                // === SECURITY MONITORING (2 permissions) ===
                CreatePermission(
                    "security",
                    "view",
                    "Access the security dashboard with failed login heatmaps, blocked IPs, and threat timelines.",
                    "الوصول إلى لوحة الأمان مع خرائط حرارية لتسجيلات الدخول الفاشلة وعناوين IP المحظورة والجداول الزمنية للتهديدات.",
                    "Security Monitoring",
                    "View Security Dashboard",
                    "عرض لوحة الأمان"
                ),
                CreatePermission(
                    "security",
                    "manage_settings",
                    "Configure security settings such as lockout policies and IP blocking rules.",
                    "تكوين إعدادات الأمان مثل سياسات القفل وقواعد حظر عناوين IP.",
                    "Security Monitoring",
                    "Manage Security Settings",
                    "إدارة إعدادات الأمان"
                ),
                // === ANALYTICS (3 permissions) ===
                CreatePermission(
                    "analytics",
                    "view",
                    "Access tenant analytics dashboard with metrics and charts for your own tenant.",
                    "الوصول إلى لوحة تحليلات المستأجر مع مقاييس ورسوم بيانية لمستأجرك.",
                    "Analytics",
                    "View Analytics",
                    "عرض التحليلات"
                ),
                CreatePermission(
                    "analytics",
                    "view_children",
                    "View analytics for descendant tenants in the hierarchy.",
                    "عرض تحليلات المستأجرين الفرعيين في التسلسل الهرمي.",
                    "Analytics",
                    "View Children Analytics",
                    "عرض تحليلات الأبناء"
                ),
                CreatePermission(
                    "analytics",
                    "export",
                    "Export analytics data as CSV, Excel, or PDF reports.",
                    "تصدير بيانات التحليلات كتقارير CSV أو Excel أو PDF.",
                    "Analytics",
                    "Export Analytics",
                    "تصدير التحليلات"
                ),
                // === SYSTEM MANAGEMENT (2 permissions) ===
                CreatePermission(
                    "system",
                    "impersonate",
                    "Gain emergency access to the system as a super administrator.",
                    "الحصول على وصول طارئ للنظام بصفتك مدير النظام الاعلى.",
                    "System Management",
                    "System Impersonation",
                    "انتحال صفة النظام"
                ),
                CreatePermission(
                    "system",
                    "manage_settings",
                    "Configure global system parameters (SMTP, Security, etc.).",
                    "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                    "System Management",
                    "System Settings",
                    "إعدادات النظام"
                ),
                // === TENANT SETTINGS (2 permissions) - For My Tenant Settings page ===
                CreatePermission(
                    "tenant_settings",
                    "view",
                    "View configuration settings for your own tenant.",
                    "عرض إعدادات التكوين الخاصة بمستأجرك.",
                    "Tenant Settings",
                    "View Tenant Settings",
                    "عرض إعدادات المستأجر"
                ),
                CreatePermission(
                    "tenant_settings",
                    "update",
                    "Modify configuration settings for your own tenant.",
                    "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                    "Tenant Settings",
                    "Update Tenant Settings",
                    "تعديل إعدادات المستأجر"
                ),
                // === RECYCLE BIN (2 permissions) ===
                CreatePermission(
                    "recycle_bin",
                    "view",
                    "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                    "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                    "Recycle Bin",
                    "View Recycle Bin",
                    "عرض سلة المحذوفات"
                ),
                CreatePermission(
                    "recycle_bin",
                    "restore",
                    "Restore soft-deleted items from the recycle bin back to active state.",
                    "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                    "Recycle Bin",
                    "Restore Deleted Items",
                    "استعادة العناصر المحذوفة"
                ),
                // ─── Notification Management ─────────────────────────────
                CreatePermission(
                    "notifications",
                    "view",
                    "View notifications and unread count.",
                    "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                    "Notification Management",
                    "View Notifications",
                    "عرض الإشعارات"
                ),
                CreatePermission(
                    "notifications",
                    "create",
                    "Send notifications to users or groups.",
                    "إرسال إشعارات للمستخدمين أو المجموعات.",
                    "Notification Management",
                    "Send Notifications",
                    "إرسال الإشعارات"
                ),
                CreatePermission(
                    "notifications",
                    "update",
                    "Mark notifications as read and update preferences.",
                    "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                    "Notification Management",
                    "Update Notifications",
                    "تحديث الإشعارات"
                ),
                CreatePermission(
                    "notifications",
                    "delete",
                    "Delete notifications permanently.",
                    "حذف الإشعارات نهائياً.",
                    "Notification Management",
                    "Delete Notifications",
                    "حذف الإشعارات"
                ),
                // === MESSAGE TEMPLATES (4 permissions) ===
                CreatePermission(
                    "message-templates",
                    "view",
                    "View email/SMS message templates.",
                    "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                    "Messaging",
                    "View Templates",
                    "عرض القوالب"
                ),
                CreatePermission(
                    "message-templates",
                    "create",
                    "Create new message templates.",
                    "إنشاء قوالب رسائل جديدة.",
                    "Messaging",
                    "Create Template",
                    "إنشاء قالب"
                ),
                CreatePermission(
                    "message-templates",
                    "update",
                    "Modify existing message templates.",
                    "تعديل قوالب الرسائل الحالية.",
                    "Messaging",
                    "Update Template",
                    "تعديل قالب"
                ),
                CreatePermission(
                    "message-templates",
                    "delete",
                    "Delete message templates.",
                    "حذف قوالب الرسائل.",
                    "Messaging",
                    "Delete Template",
                    "حذف قالب"
                ),
                // === MANUAL EMAILS (2 permissions) ===
                CreatePermission(
                    "emails",
                    "view",
                    "View sent email history and search recipients.",
                    "عرض سجل البريد المرسل والبحث عن المستلمين.",
                    "Messaging",
                    "View Emails",
                    "عرض الرسائل"
                ),
                CreatePermission(
                    "emails",
                    "create",
                    "Compose and send manual emails to admins or users.",
                    "تأليف وإرسال رسائل بريد إلكتروني يدويًا للمشرفين أو المستخدمين.",
                    "Messaging",
                    "Send Email",
                    "إرسال بريد إلكتروني"
                ),
                // === NAZEHS MANAGEMENT (4 permissions) ===
                CreatePermission(
                    "nazehs",
                    "view",
                    "View the list of nazehs and their basic information.",
                    "عرض قائمة Nazehs ومعلوماتهم الأساسية.",
                    "Nazehs Management",
                    "View Nazehs",
                    "عرض Nazehs"
                ),
                CreatePermission(
                    "nazehs",
                    "create",
                    "Create new nazehs records.",
                    "إنشاء سجلات Nazehs جديدة.",
                    "Nazehs Management",
                    "Create Nazehs",
                    "إنشاء Nazehs"
                ),
                CreatePermission(
                    "nazehs",
                    "update",
                    "Modify existing nazehs details.",
                    "تعديل تفاصيل Nazehs الحالي.",
                    "Nazehs Management",
                    "Update Nazehs",
                    "تعديل Nazehs"
                ),
                CreatePermission(
                    "nazehs",
                    "delete",
                    "Delete a nazehs record (soft delete).",
                    "حذف سجل Nazehs (حذف مؤقت).",
                    "Nazehs Management",
                    "Delete Nazehs",
                    "حذف Nazehs"
                ),
            };
            _logger.LogInformation(
                "Seeding SYSTEM_SUPER_ADMIN, SYSTEM_DEFAULT roles and {permissionsCount} permissions...",
                permissions.Count
            );
            await context.Permissions.AddRangeAsync(permissions, cancellationToken);

            // Create SYSTEM_SUPER_ADMIN role (all permissions, priority 0)
            // 🔑 IMPORTANT: Created UNLOCKED first, so Guardian trigger doesn't block
            //    permission inserts. Locked AFTER permissions are saved (Phase 2).
            var superAdminRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "System Super Admin",
                NameAr = "مدير النظام الأعلى",
                Code = "SYSTEM_SUPER_ADMIN",
                DescriptionEn = "Full system access - highest privilege",
                DescriptionAr = "وصول كامل للنظام - الصلاحية الأعلى",
                IsSystem = true,
                IsDeletable = false,
                IsPermissionLocked = false, // Phase 1: UNLOCKED so permissions can be added
                IsActive = true,
                Priority = 0, // Highest priority
                TenantId = null, // System-level
                CreatedAt = DateTime.UtcNow,
            };

            // Assign ALL permissions to SYSTEM_SUPER_ADMIN
            foreach (var permission in permissions)
            {
                superAdminRole.RolePermissions.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = superAdminRole.Id,
                        PermissionId = permission.Id,
                        RestrictedFieldsJson = "[]",
                        ScopeOverride = "all_tenants", // Use constant for consistency
                        IsActive = true,
                    }
                );
            }

            await context.Roles.AddAsync(superAdminRole, cancellationToken);

            // Create SYSTEM_DEFAULT role (no permissions, priority 999)
            var defaultRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "System Default",
                NameAr = "الافتراضي للنظام",
                Code = "SYSTEM_DEFAULT",
                DescriptionEn = "Default system role with no permissions",
                DescriptionAr = "الصلاحية الافتراضية للنظام",
                IsSystem = true,
                IsDeletable = false,
                IsDefaultRole = true, // Guardian: System default role
                IsActive = true,
                Priority = 999, // Lowest priority
                TenantId = null, // System-level
                CreatedAt = DateTime.UtcNow,
            };
            // SYSTEM_DEFAULT has NO permissions

            await context.Roles.AddAsync(defaultRole, cancellationToken);

            // Create default SuperAdmin user (system-level, no tenant)
            var superAdmin = new Admin
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash("P@ssw0rd"),
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                // System admin flags
                TenantId = null, // No tenant = system level
                IsSuperAdmin = true, // Mark as super admin
                IsProtected = true, // Guardian: Cannot delete/demote/transfer
            };

            superAdmin.AdminRoles.Add(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = superAdmin.Id,
                    RoleId = superAdminRole.Id,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );

            await context.Admins.AddAsync(superAdmin, cancellationToken);

            // ── Phase 1: Save with permissions UNLOCKED ──
            await context.SaveChangesAsync(cancellationToken);

            // ── Phase 2: Now LOCK the SuperAdmin role permissions ──
            superAdminRole.IsPermissionLocked = true;
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Seeding complete. SuperAdmin created with username 'superadmin'"
            );
        }

        // Seed Menu Items if not exists
        if (!await context.MenuItems.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Seeding menu items...");

            // ── Parent group IDs ──
            var dashboardGroupId = Guid.NewGuid();
            var systemGroupId = Guid.NewGuid();

            var menuItems = new List<MenuItem>
            {
                // ═══════════════════════════════════════════════════
                //  DASHBOARD GROUP (monitoring & analytics)
                // ═══════════════════════════════════════════════════
                new MenuItem
                {
                    Id = dashboardGroupId,
                    Slug = "dashboard-group",
                    NameEn = "Dashboard",
                    NameAr = "لوحة التحكم",
                    Href = null, // Parent group — no direct route
                    Icon = "LayoutDashboard",
                    Order = 1,
                    Resource = null, // Visible if any child is visible
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "dashboard",
                    NameEn = "Overview",
                    NameAr = "نظرة عامة",
                    Href = "/dashboard",
                    Icon = "BarChart3",
                    Order = 1,
                    ParentMenuItemId = dashboardGroupId,
                    Resource = "dashboard", // Requires dashboard.view permission
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "analytics",
                    NameEn = "Analytics",
                    NameAr = "التحليلات",
                    Href = "/analytics",
                    Icon = "TrendingUp",
                    Order = 2,
                    ParentMenuItemId = dashboardGroupId,
                    Resource = "analytics",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "audit",
                    NameEn = "Audit Log",
                    NameAr = "سجل التدقيق",
                    Href = "/audit",
                    Icon = "ScrollText",
                    Order = 3,
                    ParentMenuItemId = dashboardGroupId,
                    Resource = "audit",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "security",
                    NameEn = "Security",
                    NameAr = "الأمان",
                    Href = "/security",
                    Icon = "ShieldCheck",
                    Order = 4,
                    ParentMenuItemId = dashboardGroupId,
                    Resource = "security",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                // ═══════════════════════════════════════════════════
                //  SYSTEM GROUP (administration & configuration)
                // ═══════════════════════════════════════════════════
                new MenuItem
                {
                    Id = systemGroupId,
                    Slug = "system-group",
                    NameEn = "System",
                    NameAr = "النظام",
                    Href = null, // Parent group — no direct route
                    Icon = "Settings",
                    Order = 2,
                    Resource = null, // Visible if any child is visible
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "admins",
                    NameEn = "Admins",
                    NameAr = "المشرفون",
                    Href = "/admins",
                    Icon = "UserCog",
                    Order = 1,
                    ParentMenuItemId = systemGroupId,
                    Resource = "admins",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "roles",
                    NameEn = "Roles",
                    NameAr = "الأدوار",
                    Href = "/roles",
                    Icon = "Shield",
                    Order = 2,
                    ParentMenuItemId = systemGroupId,
                    Resource = "roles",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "permissions",
                    NameEn = "Permissions",
                    NameAr = "الصلاحيات",
                    Href = "/settings/permissions",
                    Icon = "Key",
                    Order = 3,
                    ParentMenuItemId = systemGroupId,
                    Resource = "permissions",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "menus",
                    NameEn = "Menus",
                    NameAr = "القوائم",
                    Href = "/settings/menus",
                    Icon = "Menu",
                    Order = 4,
                    ParentMenuItemId = systemGroupId,
                    Resource = "menus",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "tenants",
                    NameEn = "Tenants",
                    NameAr = "المستأجرون",
                    Href = "/tenants",
                    Icon = "Building2",
                    Order = 5,
                    ParentMenuItemId = systemGroupId,
                    Resource = "tenants",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "tenant-settings",
                    NameEn = "Tenant Settings",
                    NameAr = "إعدادات المستأجر",
                    Href = "/settings/tenant",
                    Icon = "Building",
                    Order = 6,
                    ParentMenuItemId = systemGroupId,
                    Resource = "tenant_settings",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "recycle-bin",
                    NameEn = "Recycle Bin",
                    NameAr = "سلة المحذوفات",
                    Href = "/recycle-bin",
                    Icon = "Trash2",
                    Order = 7,
                    ParentMenuItemId = systemGroupId,
                    Resource = "recycle_bin",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                // === MESSAGING GROUP ===
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "email-composer",
                    NameEn = "Email Composer",
                    NameAr = "محرر البريد الإلكتروني",
                    Href = "/messaging/email-composer",
                    Icon = "Mail",
                    Order = 8,
                    ParentMenuItemId = systemGroupId,
                    Resource = "emails",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "message-templates",
                    NameEn = "Message Templates",
                    NameAr = "قوالب الرسائل",
                    Href = "/messaging/templates",
                    Icon = "FileText",
                    Order = 9,
                    ParentMenuItemId = systemGroupId,
                    Resource = "message-templates",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "notifications-page",
                    NameEn = "Notification Sender",
                    NameAr = "مُرسل الإشعارات",
                    Href = "/messaging/notifications",
                    Icon = "Bell",
                    Order = 10,
                    ParentMenuItemId = systemGroupId,
                    Resource = "notifications",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
            };

            await context.MenuItems.AddRangeAsync(menuItems, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Menu items seeded successfully ({Count} items).",
                menuItems.Count
            );
        }

        // Seed Default Message Templates if not exists
        if (!await context.MessageTemplates.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Seeding default message templates...");

            var templates = new List<MessageTemplate>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "welcome-email",
                    Channel = MessageChannel.Email,
                    Subject = "Welcome to {{CompanyName}}!",
                    Body =
                        "<h1>Welcome, {{Name}}!</h1><p>Your account has been created successfully.</p><p>Username: {{Username}}</p>",
                    Language = "en",
                    IsActive = true,
                    Description = "Sent when a new admin account is created.",
                    PlaceholderSchema =
                        "[{\"key\":\"Name\",\"type\":\"text\",\"required\":true,\"sample\":\"Ahmed\"},{\"key\":\"Username\",\"type\":\"text\",\"required\":true,\"sample\":\"ahmed.admin\"},{\"key\":\"CompanyName\",\"type\":\"text\",\"required\":true,\"sample\":\"NEXORA\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "welcome-email",
                    Channel = MessageChannel.Email,
                    Subject = "مرحبًا بك في {{CompanyName}}!",
                    Body =
                        "<h1>مرحبًا، {{Name}}!</h1><p>تم إنشاء حسابك بنجاح.</p><p>اسم المستخدم: {{Username}}</p>",
                    Language = "ar",
                    IsActive = true,
                    Description = "يُرسل عند إنشاء حساب مشرف جديد.",
                    PlaceholderSchema =
                        "[{\"key\":\"Name\",\"type\":\"text\",\"required\":true,\"sample\":\"Ahmed\"},{\"key\":\"Username\",\"type\":\"text\",\"required\":true,\"sample\":\"ahmed.admin\"},{\"key\":\"CompanyName\",\"type\":\"text\",\"required\":true,\"sample\":\"NEXORA\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "password-reset",
                    Channel = MessageChannel.Email,
                    Subject = "Password Reset Request",
                    Body =
                        "<p>Hello {{Name}},</p><p>A password reset was requested for your account.</p><p>Your new temporary password is: <strong>{{TempPassword}}</strong></p><p>Please change it after logging in.</p>",
                    Language = "en",
                    IsActive = true,
                    Description = "Sent when an admin's password is reset by a super admin.",
                    PlaceholderSchema =
                        "[{\"key\":\"Name\",\"type\":\"text\",\"required\":true,\"sample\":\"Ahmed\"},{\"key\":\"TempPassword\",\"type\":\"text\",\"required\":true,\"sample\":\"Temp@123\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "password-reset",
                    Channel = MessageChannel.Email,
                    Subject = "طلب إعادة تعيين كلمة المرور",
                    Body =
                        "<p>مرحبًا {{Name}}،</p><p>تم طلب إعادة تعيين كلمة المرور لحسابك.</p><p>كلمة المرور المؤقتة الجديدة هي: <strong>{{TempPassword}}</strong></p><p>يرجى تغييرها بعد تسجيل الدخول.</p>",
                    Language = "ar",
                    IsActive = true,
                    Description = "يُرسل عند إعادة تعيين كلمة المرور من قبل مدير النظام.",
                    PlaceholderSchema =
                        "[{\"key\":\"Name\",\"type\":\"text\",\"required\":true,\"sample\":\"Ahmed\"},{\"key\":\"TempPassword\",\"type\":\"text\",\"required\":true,\"sample\":\"Temp@123\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "account-deactivated",
                    Channel = MessageChannel.Email,
                    Subject = "Account Deactivated",
                    Body =
                        "<p>Hello {{Name}},</p><p>Your account has been deactivated. If you believe this is a mistake, please contact your system administrator.</p>",
                    Language = "en",
                    IsActive = true,
                    Description = "Sent when an admin account is deactivated.",
                    PlaceholderSchema =
                        "[{\"key\":\"Name\",\"type\":\"text\",\"required\":true,\"sample\":\"Ahmed\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Key = "otp-verification",
                    Channel = MessageChannel.SMS,
                    Subject = null,
                    Body =
                        "Your verification code is: {{OtpCode}}. Expires in {{ExpiryMinutes}} minutes.",
                    Language = "en",
                    IsActive = true,
                    Description = "SMS OTP verification code.",
                    PlaceholderSchema =
                        "[{\"key\":\"OtpCode\",\"type\":\"text\",\"required\":true,\"sample\":\"123456\"},{\"key\":\"ExpiryMinutes\",\"type\":\"number\",\"required\":true,\"sample\":\"5\"}]",
                    CreatedAt = DateTime.UtcNow,
                },
            };

            await context.MessageTemplates.AddRangeAsync(templates, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Default message templates seeded ({Count} templates).",
                templates.Count
            );
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static Permission CreatePermission(
        string resource,
        string action,
        string descriptionEn, // detailed English description
        string descriptionAr, // detailed Arabic description
        string category,
        string? nameEn = null,
        string? nameAr = null
    )
    {
        return new Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            DescriptionEn = descriptionEn,
            DescriptionAr = descriptionAr,
            Category = category,
            NameEn =
                nameEn
                ?? $"{char.ToUpper(resource[0])}{resource[1..]} - {char.ToUpper(action[0])}{action[1..]}",
            NameAr = nameAr,
            DefaultScope = "own_tenant",
            IsSystem = true,
            IsActive = true,
        };
    }

    /// <summary>
    /// Ensures Oracle triggers for guardian protection rules exist.
    /// Uses CREATE OR REPLACE so it's idempotent and safe to run on every startup.
    /// </summary>
    private async Task EnsureGuardianTriggersAsync(IdentityDbContext context, CancellationToken ct)
    {
        _logger.LogDebug("Ensuring guardian triggers exist...");

        // Trigger 1: Prevent deletion of protected admins or last super admin
        await context.Database.ExecuteSqlRawAsync(
            @"
CREATE OR REPLACE TRIGGER CQRS.TR_GUARDIAN_ADMIN_DELETE
BEFORE DELETE ON CQRS.ADMINS
FOR EACH ROW
BEGIN
    -- Block protected admins
    IF :OLD.ISPROTECTED = 1 THEN
        RAISE_APPLICATION_ERROR(-20001, 'GUARDIAN_ERROR: Cannot delete protected super admin');
    END IF;
    
    -- Block last super admin in tenant
    IF :OLD.ISLASTSUPERADMININTENANT = 1 THEN
        RAISE_APPLICATION_ERROR(-20002, 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant');
    END IF;
END;",
            ct
        );

        // Trigger 2: Prevent deletion of protected roles (super admin, default)
        await context.Database.ExecuteSqlRawAsync(
            @"
CREATE OR REPLACE TRIGGER CQRS.TR_GUARDIAN_ROLE_DELETE
BEFORE DELETE ON CQRS.ROLES
FOR EACH ROW
BEGIN
    -- Block non-deletable roles
    IF :OLD.ISDELETABLE = 0 THEN
        RAISE_APPLICATION_ERROR(-20003, 'GUARDIAN_ERROR: This role is marked as non-deletable');
    END IF;
    
    -- Block tenant super admin roles
    IF :OLD.ISTENANTSUPERADMIN = 1 THEN
        RAISE_APPLICATION_ERROR(-20004, 'GUARDIAN_ERROR: Cannot delete tenant super admin role');
    END IF;
    
    -- Block default roles
    IF :OLD.ISDEFAULTROLE = 1 THEN
        RAISE_APPLICATION_ERROR(-20005, 'GUARDIAN_ERROR: Cannot delete default role');
    END IF;
END;",
            ct
        );

        // Trigger 3: Prevent permission changes on locked roles (INSERT)
        await context.Database.ExecuteSqlRawAsync(
            @"
CREATE OR REPLACE TRIGGER CQRS.TR_GUARDIAN_ROLEPERM_INSERT
BEFORE INSERT ON CQRS.ROLEPERMISSIONS
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ISPERMISSIONLOCKED INTO v_is_locked 
    FROM CQRS.ROLES WHERE ID = :NEW.ROLEID;
    
    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20006, 'GUARDIAN_ERROR: Cannot add permissions to locked role');
    END IF;
END;",
            ct
        );

        // Trigger 4: Prevent permission changes on locked roles (DELETE)
        await context.Database.ExecuteSqlRawAsync(
            @"
CREATE OR REPLACE TRIGGER CQRS.TR_GUARDIAN_ROLEPERM_DELETE
BEFORE DELETE ON CQRS.ROLEPERMISSIONS
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ISPERMISSIONLOCKED INTO v_is_locked 
    FROM CQRS.ROLES WHERE ID = :OLD.ROLEID;
    
    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20007, 'GUARDIAN_ERROR: Cannot remove permissions from locked role');
    END IF;
END;",
            ct
        );

        _logger.LogDebug("Guardian triggers ensured successfully");
    }
}
