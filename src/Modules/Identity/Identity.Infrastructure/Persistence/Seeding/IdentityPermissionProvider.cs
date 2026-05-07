using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Identity";

    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        return new List<PermissionDefinition>
        {
            // â•â•â• ADMIN MANAGEMENT (12 permissions) â•â•â•
            new PermissionDefinition(
                "admins",
                "view",
                "View the list of system administrators and their basic information.",
                "عرض قائمة مشرفي النظام ومعلوماتهم الأساسية.",
                "Admin Management",
                "View Admins",
                "عرض المشرفين",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "view_details",
                "View detailed profile, activity logs, and specific settings of an administrator.",
                "عرض الملف الشخصي المفصل وسجلات النشاط والإعدادات الخاصة بالمشرف.",
                "Admin Management",
                "View Admin Details",
                "عرض تفاصيل المشرف",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "create",
                "Create new administrator accounts and assign initial roles.",
                "إنشاء حسابات مشرفين جديدة وتعيين الأدوار الأولية لهم.",
                "Admin Management",
                "Create Admin",
                "إنشاء مشرف",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "update",
                "Modify existing administrator details, including contact info and status.",
                "تعديل تفاصيل المشرفين الحاليين، بما في ذلك معلومات الاتصال والحالة.",
                "Admin Management",
                "Update Admin",
                "تعديل المشرف",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "delete",
                "Permanently remove an administrator account from the system.",
                "حذف حساب مشرف نهائياً من النظام.",
                "Admin Management",
                "Delete Admin",
                "حذف المشرف",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "assign_roles",
                "Grant or revoke roles for an administrator, effectively changing their permissions.",
                "منح أو سحب الأدوار من المشرف، مما يغير صلاحياته بشكل فعال.",
                "Admin Management",
                "Assign Roles",
                "تعيين الأدوار",
                RequiredFeature: "Identity.Admins.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "reset_password",
                "Force a password reset for an administrator's account.",
                "فرض إعادة تعيين كلمة المرور لحساب المشرف.",
                "Admin Management",
                "Reset Password",
                "إعادة تعيين كلمة المرور",
                RequiredFeature: "Identity.Admins.ResetPassword.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_activate",
                "Activate multiple administrator accounts simultaneously.",
                "تفعيل حسابات مشرفين متعددة في وقت واحد.",
                "Admin Management",
                "Bulk Activate",
                "تفعيل بالجملة",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_deactivate",
                "Deactivate multiple administrator accounts simultaneously (suspend access).",
                "إلغاء تفعيل حسابات مشرفين متعددة في وقت واحد (تعليق الوصول).",
                "Admin Management",
                "Bulk Deactivate",
                "إلغاء التفعيل بالجملة",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "bulk_delete",
                "Delete multiple administrator accounts simultaneously.",
                "حذف حسابات مشرفين متعددة في وقت واحد.",
                "Admin Management",
                "Bulk Delete",
                "حذف بالجملة",
                RequiredFeature: "Identity.BulkOperations.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "impersonate",
                "Log in as another administrator to perform actions on their behalf.",
                "تسجيل الدخول كمشرف آخر للقيام بإجراءات نيابة عنه.",
                "Admin Management",
                "Impersonate Admin",
                "انتحال صفة مشرف",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "admins",
                "transfer",
                "Move an administrator account from one tenant to another.",
                "نقل حساب مشرف من مستأجر إلى آخر.",
                "Admin Management",
                "Transfer Admin",
                "نقل مشرف",
                RequiredFeature: "Identity.Admins.Transfer.Enabled"
            ),
            // â•â•â• ROLE MANAGEMENT (6 permissions) â•â•â•
            new PermissionDefinition(
                "roles",
                "view",
                "View defined roles and their assigned permissions.",
                "عرض الأدوار المعرفة والصلاحيات المخصصة لها.",
                "Role Management",
                "View Roles",
                "عرض الأدوار",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "create",
                "Define new roles and select their initial permission set.",
                "تعريف أدوار جديدة وتحديد مجموعة الصلاحيات الأولية لها.",
                "Role Management",
                "Create Role",
                "إنشاء دور",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "update",
                "Modify existing roles, changing their name or description.",
                "تعديل الأدوار الحالية، وتغيير أسمائها أو وصفها.",
                "Role Management",
                "Update Role",
                "تعديل الدور",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "delete",
                "Remove a role definition provided it is not assigned to active users.",
                "حذف تعريف الدور بشرط عدم تعيينه لمستخدمين نشطين.",
                "Role Management",
                "Delete Role",
                "حذف الدور",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "manage_permissions",
                "Add or remove specific permissions from an existing role.",
                "إضافة أو إزالة صلاحيات محددة من دور موجود.",
                "Role Management",
                "Manage Permissions",
                "إدارة الصلاحيات",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            new PermissionDefinition(
                "roles",
                "clone",
                "Create a copy of an existing role to use as a template.",
                "إنشاء نسخة من دور موجود لاستخدامه كقالب.",
                "Role Management",
                "Clone Role",
                "نسخ دور",
                RequiredFeature: "Identity.Roles.Clone.Enabled"
            ),
            // â•â•â• USER GROUP MANAGEMENT (4 permissions) â•â•â•
            new PermissionDefinition(
                "user_groups",
                "view",
                "View defined user groups and their assigned roles and restrictions.",
                "عرض مجموعات المستخدمين المعرفة والأدوار والقيود المخصصة لها.",
                "User Group Management",
                "View User Groups",
                "عرض مجموعات المستخدمين",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "create",
                "Create new user groups for batch permission assignment.",
                "إنشاء مجموعات مستخدمين جديدة لتعيين الصلاحيات بالجملة.",
                "User Group Management",
                "Create User Group",
                "إنشاء مجموعة مستخدمين",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "update",
                "Modify user groups, including members, roles, and restrictions.",
                "تعديل مجموعات المستخدمين، بما في ذلك الأعضاء والأدوار والقيود.",
                "User Group Management",
                "Update User Group",
                "تعديل مجموعة المستخدمين",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            new PermissionDefinition(
                "user_groups",
                "delete",
                "Delete a user group definition.",
                "حذف تعريف مجموعة المستخدمين.",
                "User Group Management",
                "Delete User Group",
                "حذف مجموعة المستخدمين",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            // â•â•â• PERMISSION MANAGEMENT (1 permission) â•â•â•
            new PermissionDefinition(
                "permissions",
                "view",
                "View the master list of all available system permissions.",
                "عرض القائمة الرئيسية لجميع صلاحيات النظام المتاحة.",
                "Permission Management",
                "View Permissions",
                "عرض الصلاحيات",
                RequiredFeature: "Identity.Roles.Enabled"
            ),
            // â•â•â• TENANT MANAGEMENT (12 permissions) â•â•â•
            new PermissionDefinition(
                "tenants",
                "view",
                "View the hierarchy and list of tenants in the system.",
                "عرض التسلسل الهرمي وقائمة المستأجرين في النظام.",
                "Tenant Management",
                "View Tenants",
                "عرض المستأجرين",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_details",
                "View detailed information and statistics for a specific tenant.",
                "عرض المعلومات التفصيلية والإحصائيات الخاصة بمستأجر معين.",
                "Tenant Management",
                "View Tenant Details",
                "عرض تفاصيل المستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_subTenants",
                "View the list of child/sub-tenants for a specific tenant.",
                "عرض قائمة المستأجرين الفرعيين لمستأجر معين.",
                "Tenant Management",
                "View Sub-Tenants",
                "عرض المستأجرين الفرعيين",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "drill_down",
                "Switch context to a child tenant (Enter Tenant World). Guard permission - no endpoint.",
                "التبديل إلى سياق مستأجر فرعي (دخول عالم المستأجر). صلاحية حماية - بدون نقطة نهاية.",
                "Tenant Management",
                "Drill Down",
                "الدخول للمستأجر",
                RequiredFeature: "Identity.DrillDown.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_admins",
                "View the list of administrators specific to a tenant.",
                "عرض قائمة المشرفين الخاصين بمستأجر معين.",
                "Tenant Management",
                "View Tenant Admins",
                "عرض مشرفي المستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "view_roles",
                "View the roles defined specifically within a tenant.",
                "عرض الأدوار المعرفة بشكل خاص داخل المستأجر.",
                "Tenant Management",
                "View Tenant Roles",
                "عرض أدوار المستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "create",
                "Provision a new tenant space within the system.",
                "توفير مساحة مستأجر جديدة داخل النظام.",
                "Tenant Management",
                "Create Tenant",
                "إنشاء مستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "update",
                "Update tenant details, branding, or contact information.",
                "تحديث تفاصيل المستأجر، العلامة التجارية، أو معلومات الاتصال.",
                "Tenant Management",
                "Update Tenant",
                "تعديل المستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "delete",
                "Permanently delete a tenant and all associated data.",
                "حذف مستأجر وجميع البيانات المرتبطة به نهائياً.",
                "Tenant Management",
                "Delete Tenant",
                "حذف المستأجر",
                RequiredFeature: "Tenancy.Management.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "cascade_delete",
                "Delete a tenant along with all its descendant tenants, admins, roles, and users.",
                "حذف مستأجر مع جميع المستأجرين الفرعيين والمسؤولين والأدوار والمستخدمين.",
                "Tenant Management",
                "Cascade Delete Tenant",
                "حذف متتالي للمستأجر",
                RequiredFeature: "Identity.CascadeDelete.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "manage_quotas",
                "Adjust limits on users, storage, or other resources for a tenant.",
                "تعديل حدود المستخدمين، التخزين، أو الموارد الأخرى للمستأجر.",
                "Tenant Management",
                "Manage Quotas",
                "إدارة الحصص",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenants",
                "manage_settings",
                "Configure tenant-specific system settings and preferences.",
                "تكوين إعدادات وتفضيلات النظام الخاصة بالمستأجر.",
                "Tenant Management",
                "Manage Settings",
                "إدارة الإعدادات",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            // â•â•â• MENU MANAGEMENT (7 permissions) â•â•â•
            new PermissionDefinition(
                "menus",
                "view",
                "View the navigation menu structure configuration.",
                "عرض تكوين هيكل قائمة التنقل.",
                "Menu Management",
                "View Menus",
                "عرض القوائم",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "create",
                "Add new items to the system navigation menu.",
                "إضافة عناصر جديدة إلى قائمة تنقل النظام.",
                "Menu Management",
                "Create Menu",
                "إنشاء قائمة",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "update",
                "Modify existing menu items, including labels and links.",
                "تعديل عناصر القائمة الحالية، بما في ذلك التسميات والروابط.",
                "Menu Management",
                "Update Menu",
                "تعديل القائمة",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "delete",
                "Remove items from the system navigation menu.",
                "إزالة عناصر من قائمة تنقل النظام.",
                "Menu Management",
                "Delete Menu",
                "حذف القائمة",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "manage_links",
                "Configure internal/external links associated with menu items.",
                "تكوين الروابط الداخلية/الخارجية المرتبطة بعناصر القائمة.",
                "Menu Management",
                "Manage Link Pages",
                "إدارة صفحات الروابط",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "customize",
                "Customize personal menu layout, names, and visibility.",
                "تخصيص تخطيط وأسماء ورؤية القائمة الشخصية.",
                "Menu Management",
                "Customize Own Menu",
                "تخصيص القائمة الخاصة",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "customize_tenant",
                "Customize menu layout for all users in the tenant.",
                "تخصيص تخطيط القائمة لجميع مستخدمي المستأجر.",
                "Menu Management",
                "Customize Tenant Menu",
                "تخصيص قائمة المستأجر",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            // â•â•â• AUDIT MANAGEMENT (4 permissions) â•â•â•
            new PermissionDefinition(
                "audit",
                "view",
                "Access and search the system security and activity logs.",
                "الوصول والبحث في سجلات أمان ونشاط النظام.",
                "Audit Management",
                "View Audit Logs",
                "عرض سجلات التدقيق",
                RequiredFeature: "Identity.Audit.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "export",
                "Download audit logs for external compliance review.",
                "تنزيل سجلات التدقيق للمراجعة الخارجية والامتثال.",
                "Audit Management",
                "Export Audit Logs",
                "تصدير سجلات التدقيق",
                RequiredFeature: "Identity.Audit.Export.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "view_children",
                "View audit logs for descendant tenants in the hierarchy.",
                "عرض سجلات التدقيق للمستأجرين الفرعيين في التسلسل الهرمي.",
                "Audit Management",
                "View Children Audit",
                "عرض تدقيق الأبناء",
                RequiredFeature: "Identity.Audit.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "export_pdf",
                "Export audit logs as formatted PDF reports.",
                "تصدير سجلات التدقيق كتقارير PDF منسقة.",
                "Audit Management",
                "Export Audit PDF",
                "تصدير تدقيق PDF",
                RequiredFeature: "Identity.Audit.Export.Enabled"
            ),
            // â•â•â• DASHBOARD (2 permissions) â•â•â•
            new PermissionDefinition(
                "dashboard",
                "view",
                "Access the system overview dashboard with KPI cards and charts.",
                "الوصول إلى لوحة نظرة عامة على النظام مع بطاقات المؤشرات والرسوم البيانية.",
                "Dashboard",
                "View Dashboard",
                "عرض لوحة التحكم",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "dashboard",
                "view_system",
                "Access system-wide dashboard metrics across all tenants.",
                "الوصول إلى مقاييس لوحة التحكم على مستوى النظام عبر جميع المستأجرين.",
                "Dashboard",
                "View System Dashboard",
                "عرض لوحة التحكم الشاملة",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // â•â•â• SECURITY MONITORING (2 permissions) â•â•â•
            new PermissionDefinition(
                "security",
                "view",
                "Access the security dashboard with failed login heatmaps, blocked IPs, and threat timelines.",
                "الوصول إلى لوحة الأمان مع خرائط حرارية لتسجيلات الدخول الفاشلة وعناوين IP المحظورة والجداول الزمنية للتهديدات.",
                "Security Monitoring",
                "View Security Dashboard",
                "عرض لوحة الأمان",
                RequiredFeature: "Identity.SecurityPage.Enabled"
            ),
            new PermissionDefinition(
                "security",
                "manage_settings",
                "Configure security settings such as lockout policies and IP blocking rules.",
                "تكوين إعدادات الأمان مثل سياسات القفل وقواعد حظر عناوين IP.",
                "Security Monitoring",
                "Manage Security Settings",
                "إدارة إعدادات الأمان",
                RequiredFeature: "Identity.SecurityPage.Enabled"
            ),
            // â•â•â• ANALYTICS (3 permissions) â•â•â•
            new PermissionDefinition(
                "analytics",
                "view",
                "Access tenant analytics dashboard with metrics and charts for your own tenant.",
                "الوصول إلى لوحة تحليلات المستأجر مع مقاييس ورسوم بيانية لمستأجرك.",
                "Analytics",
                "View Analytics",
                "عرض التحليلات",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "analytics",
                "view_children",
                "View analytics for descendant tenants in the hierarchy.",
                "عرض تحليلات المستأجرين الفرعيين في التسلسل الهرمي.",
                "Analytics",
                "View Children Analytics",
                "عرض تحليلات الأبناء",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            new PermissionDefinition(
                "analytics",
                "export",
                "Export analytics data as CSV, Excel, or PDF reports.",
                "تصدير بيانات التحليلات كتقارير CSV أو Excel أو PDF.",
                "Analytics",
                "Export Analytics",
                "تصدير التحليلات",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // â•â•â• SYSTEM MANAGEMENT (2 permissions) â•â•â•
            new PermissionDefinition(
                "system",
                "impersonate",
                "Gain emergency access to the system as a super administrator.",
                "الحصول على وصول طارئ للنظام بصفتك مدير النظام الأعلى.",
                "System Management",
                "System Impersonation",
                "انتحال صفة النظام",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "system",
                "manage_settings",
                "Configure global system parameters (SMTP, Security, etc.).",
                "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                "System Management",
                "System Settings",
                "إعدادات النظام",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            // â•â•â• TENANT SETTINGS (2 permissions) â•â•â•
            new PermissionDefinition(
                "tenant_settings",
                "view",
                "View configuration settings for your own tenant.",
                "عرض إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "View Tenant Settings",
                "عرض إعدادات المستأجر",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenant_settings",
                "update",
                "Modify configuration settings for your own tenant.",
                "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                "Tenant Settings",
                "Update Tenant Settings",
                "تعديل إعدادات المستأجر",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            // â•â•â• RECYCLE BIN (2 permissions) â•â•â•
            new PermissionDefinition(
                "recycle_bin",
                "view",
                "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                "Recycle Bin",
                "View Recycle Bin",
                "عرض سلة المحذوفات",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            new PermissionDefinition(
                "recycle_bin",
                "restore",
                "Restore soft-deleted items from the recycle bin back to active state.",
                "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                "Recycle Bin",
                "Restore Deleted Items",
                "استعادة العناصر المحذوفة",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            // â•â•â• NOTIFICATION MANAGEMENT (4 permissions) â•â•â•
            new PermissionDefinition(
                "notifications",
                "view",
                "View notifications and unread count.",
                "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                "Notification Management",
                "View Notifications",
                "عرض الإشعارات",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "create",
                "Send notifications to users or groups.",
                "إرسال إشعارات للمستخدمين أو المجموعات.",
                "Notification Management",
                "Send Notifications",
                "إرسال الإشعارات",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "update",
                "Mark notifications as read and update preferences.",
                "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                "Notification Management",
                "Update Notifications",
                "تحديث الإشعارات",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "delete",
                "Delete notifications permanently.",
                "حذف الإشعارات نهائياً.",
                "Notification Management",
                "Delete Notifications",
                "حذف الإشعارات",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            // â•â•â• MESSAGE TEMPLATES (4 permissions) â•â•â•
            new PermissionDefinition(
                "message-templates",
                "view",
                "View email/SMS message templates.",
                "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                "Messaging",
                "View Templates",
                "عرض القوالب",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "create",
                "Create new message templates.",
                "إنشاء قوالب رسائل جديدة.",
                "Messaging",
                "Create Template",
                "إنشاء قالب",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "update",
                "Modify existing message templates.",
                "تعديل قوالب الرسائل الحالية.",
                "Messaging",
                "Update Template",
                "تعديل قالب",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "delete",
                "Delete message templates.",
                "حذف قوالب الرسائل.",
                "Messaging",
                "Delete Template",
                "حذف قالب",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            // â•â•â• MANUAL EMAILS (2 permissions) â•â•â•
            new PermissionDefinition(
                "emails",
                "view",
                "View sent email history and search recipients.",
                "عرض سجل البريد المرسل والبحث عن المستلمين.",
                "Messaging",
                "View Emails",
                "عرض الرسائل",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
            new PermissionDefinition(
                "emails",
                "create",
                "Compose and send manual emails to admins or users.",
                "تأليف وإرسال رسائل بريد إلكتروني يدوياً للمشرفين أو المستخدمين.",
                "Messaging",
                "Send Email",
                "إرسال بريد إلكتروني",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
            // â•â•â• WEBHOOK MANAGEMENT (4 permissions) â•â•â•
            new PermissionDefinition(
                "webhooks",
                "view",
                "View webhook subscriptions, delivery logs, and available events.",
                "عرض اشتراكات الويب هوك وسجلات التسليم والأحداث المتاحة.",
                "Webhooks",
                "View Webhooks",
                "عرض الويب هوك",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "create",
                "Create new webhook subscriptions for event notifications.",
                "إنشاء اشتراكات ويب هوك جديدة لإشعارات الأحداث.",
                "Webhooks",
                "Create Webhook",
                "إنشاء ويب هوك",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "update",
                "Modify webhook subscriptions, toggle active state, rotate secrets, and send test pings.",
                "تعديل اشتراكات الويب هوك، تبديل الحالة النشطة، تدوير المفاتيح السرية، وإرسال اختبارات.",
                "Webhooks",
                "Update Webhook",
                "تعديل ويب هوك",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "delete",
                "Delete webhook subscriptions and all associated delivery logs.",
                "حذف اشتراكات الويب هوك وجميع سجلات التسليم المرتبطة بها.",
                "Webhooks",
                "Delete Webhook",
                "حذف ويب هوك",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            // ═══ IDENTITY PROVIDERS (4 permissions) ═══
            new PermissionDefinition(
                "identity_providers",
                "view",
                "View configured OIDC/OAuth2/SAML identity providers.",
                "عرض موفري الهوية OIDC/OAuth2/SAML المُهيأين.",
                "SSO & Identity",
                "View Identity Providers",
                "عرض موفري الهوية",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "create",
                "Add new OIDC, OAuth2 or SAML identity provider configurations.",
                "إضافة تكوينات موفر هوية OIDC أو OAuth2 أو SAML جديدة.",
                "SSO & Identity",
                "Create Identity Provider",
                "إنشاء موفر هوية",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "update",
                "Modify existing identity provider settings, credentials, and claim mappings.",
                "تعديل إعدادات موفر الهوية الحالية والبيانات الاعتمادية وتعيينات المطالبات.",
                "SSO & Identity",
                "Update Identity Provider",
                "تعديل موفر الهوية",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "delete",
                "Remove an identity provider configuration.",
                "إزالة تكوين موفر الهوية.",
                "SSO & Identity",
                "Delete Identity Provider",
                "حذف موفر الهوية",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            // ═══ OAUTH APPLICATIONS (4 permissions) ═══
            new PermissionDefinition(
                "oauth_apps",
                "view",
                "View registered OAuth2 client applications and their settings.",
                "عرض تطبيقات عميل OAuth2 المسجلة وإعداداتها.",
                "SSO & Identity",
                "View OAuth Apps",
                "عرض تطبيقات OAuth"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "create",
                "Register new OAuth2 client applications and generate credentials.",
                "تسجيل تطبيقات عميل OAuth2 جديدة وإنشاء بيانات الاعتماد.",
                "SSO & Identity",
                "Create OAuth App",
                "إنشاء تطبيق OAuth"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "update",
                "Modify OAuth2 application settings, redirect URIs and scopes.",
                "تعديل إعدادات تطبيق OAuth2 وعناوين URI للإعادة التوجيه والنطاقات.",
                "SSO & Identity",
                "Update OAuth App",
                "تعديل تطبيق OAuth"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "delete",
                "Delete an OAuth2 application and revoke all its issued tokens.",
                "حذف تطبيق OAuth2 وإبطال جميع الرموز المُصدَرة له.",
                "SSO & Identity",
                "Delete OAuth App",
                "حذف تطبيق OAuth"
            ),
            // ═══ THEMES (4 permissions) ═══
            new PermissionDefinition(
                "themes",
                "view",
                "View available UI themes and the active theme.",
                "عرض سمات واجهة المستخدم المتاحة والسمة النشطة.",
                "Customization",
                "View Themes",
                "عرض السمات",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "create",
                "Create and upload custom UI themes.",
                "إنشاء وتحميل سمات واجهة مستخدم مخصصة.",
                "Customization",
                "Create Theme",
                "إنشاء سمة",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "update",
                "Modify theme settings, color palettes, typography, and set the active theme.",
                "تعديل إعدادات السمة ولوحات الألوان والطباعة وتعيين السمة النشطة.",
                "Customization",
                "Update Theme",
                "تعديل السمة",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "delete",
                "Remove a custom theme from the theme library.",
                "إزالة سمة مخصصة من مكتبة السمات.",
                "Customization",
                "Delete Theme",
                "حذف السمة",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            // ═══ USER MANAGEMENT (7 permissions) ═══
            new PermissionDefinition(
                "users",
                "view",
                "View the list of end-users (clients) and their basic information.",
                "عرض قائمة المستخدمين النهائيين (العملاء) ومعلوماتهم الأساسية.",
                "User Management",
                "View Users",
                "عرض المستخدمين"
            ),
            new PermissionDefinition(
                "users",
                "update",
                "Modify user account details, status, and profile information.",
                "تعديل تفاصيل حساب المستخدم والحالة ومعلومات الملف الشخصي.",
                "User Management",
                "Update User",
                "تعديل المستخدم"
            ),
            new PermissionDefinition(
                "users",
                "delete",
                "Soft-delete a user account from the system.",
                "حذف حساب مستخدم من النظام (حذف ناعم).",
                "User Management",
                "Delete User",
                "حذف المستخدم"
            ),
            new PermissionDefinition(
                "users",
                "unlock",
                "Unlock a user account that has been locked due to failed login attempts.",
                "إلغاء قفل حساب مستخدم تم قفله بسبب محاولات تسجيل دخول فاشلة.",
                "User Management",
                "Unlock User",
                "إلغاء قفل المستخدم"
            ),
            new PermissionDefinition(
                "users",
                "reset_password",
                "Force a password reset for a user account.",
                "فرض إعادة تعيين كلمة المرور لحساب المستخدم.",
                "User Management",
                "Reset User Password",
                "إعادة تعيين كلمة مرور المستخدم",
                RequiredFeature: "Identity.Users.ResetPassword.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "impersonate",
                "Log in as an end-user to perform actions on their behalf.",
                "تسجيل الدخول كمستخدم نهائي للقيام بإجراءات نيابة عنه.",
                "User Management",
                "Impersonate User",
                "انتحال صفة مستخدم",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "assign_group",
                "Assign or remove users from user groups.",
                "تعيين المستخدمين أو إزالتهم من مجموعات المستخدمين.",
                "User Management",
                "Assign User to Group",
                "تعيين مستخدم لمجموعة",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            // ═══ PROFILE (2 permissions) ═══
            new PermissionDefinition(
                "profile",
                "view",
                "View own admin profile, activity history, and linked accounts.",
                "عرض ملف المشرف الشخصي وسجل النشاط والحسابات المرتبطة.",
                "Profile",
                "View Profile",
                "عرض الملف الشخصي"
            ),
            new PermissionDefinition(
                "profile",
                "update",
                "Update own admin profile details, password, and notification preferences.",
                "تحديث تفاصيل ملف المشرف الشخصي وكلمة المرور وتفضيلات الإشعارات.",
                "Profile",
                "Update Profile",
                "تعديل الملف الشخصي"
            ),
                }.AsReadOnly();
    }
}
