using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Identity";

    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        return new List<PermissionDefinition>
        {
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
            // ═══ TENANT MANAGEMENT (12 permissions) ═══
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
            // ═══ MENU MANAGEMENT (7 permissions) ═══
            new PermissionDefinition(
                "menus",
                "view",
                "View the navigation menu structure configuration.",
                "عرض تكوين هيكل قائمة التنقل.",
                "View Menus",
                "عرض القوائم",
                "Menu Management",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "create",
                "Add new items to the system navigation menu.",
                "إضافة عناصر جديدة إلى قائمة تنقل النظام.",
                "Create Menu",
                "إنشاء قائمة",
                "Menu Management",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "update",
                "Modify existing menu items, including labels and links.",
                "تعديل عناصر القائمة الحالية، بما في ذلك التسميات والروابط.",
                "Update Menu",
                "تعديل القائمة",
                "Menu Management",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "delete",
                "Remove items from the system navigation menu.",
                "إزالة عناصر من قائمة تنقل النظام.",
                "Delete Menu",
                "حذف القائمة",
                "Menu Management",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "manage_links",
                "Configure internal/external links associated with menu items.",
                "تكوين الروابط الداخلية/الخارجية المرتبطة بعناصر القائمة.",
                "Manage Link Pages",
                "إدارة صفحات الروابط",
                "Menu Management",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "customize",
                "Customize personal menu layout, names, and visibility.",
                "تخصيص تخطيط وأسماء ورؤية القائمة الشخصية.",
                "Customize Own Menu",
                "تخصيص القائمة الخاصة",
                "Menu Management",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "menus",
                "customize_tenant",
                "Customize menu layout for all users in the tenant.",
                "تخصيص تخطيط القائمة لجميع مستخدمي المستأجر.",
                "Customize Tenant Menu",
                "تخصيص قائمة المستأجر",
                "Menu Management",
                RequiredFeature: "Identity.MenuCustomization.Enabled"
            ),
            // ═══ AUDIT MANAGEMENT (4 permissions) ═══
            new PermissionDefinition(
                "audit",
                "view",
                "Access and search the system security and activity logs.",
                "الوصول والبحث في سجلات أمان ونشاط النظام.",
                "View Audit Logs",
                "عرض سجلات التدقيق",
                "Audit Management",
                RequiredFeature: "Identity.Audit.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "export",
                "Download audit logs for external compliance review.",
                "تنزيل سجلات التدقيق للمراجعة الخارجية والامتثال.",
                "Export Audit Logs",
                "تصدير سجلات التدقيق",
                "Audit Management",
                RequiredFeature: "Identity.Audit.Export.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "view_children",
                "View audit logs for descendant tenants in the hierarchy.",
                "عرض سجلات التدقيق للمستأجرين الفرعيين في التسلسل الهرمي.",
                "View Children Audit",
                "عرض تدقيق الأبناء",
                "Audit Management",
                RequiredFeature: "Identity.Audit.Enabled"
            ),
            new PermissionDefinition(
                "audit",
                "export_pdf",
                "Export audit logs as formatted PDF reports.",
                "تصدير سجلات التدقيق كتقارير PDF منسقة.",
                "Export Audit PDF",
                "تصدير تدقيق PDF",
                "Audit Management",
                RequiredFeature: "Identity.Audit.Export.Enabled"
            ),
            // ═══ DASHBOARD (2 permissions) ═══
            new PermissionDefinition(
                "dashboard",
                "view",
                "Access the system overview dashboard with KPI cards and charts.",
                "الوصول إلى لوحة نظرة عامة على النظام مع بطاقات المؤشرات والرسوم البيانية.",
                "View Dashboard",
                "عرض لوحة التحكم",
                "Dashboard",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "dashboard",
                "view_system",
                "Access system-wide dashboard metrics across all tenants.",
                "الوصول إلى مقاييس لوحة التحكم على مستوى النظام عبر جميع المستأجرين.",
                "View System Dashboard",
                "عرض لوحة التحكم الشاملة",
                "Dashboard",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // ═══ SECURITY MONITORING (2 permissions) ═══
            new PermissionDefinition(
                "security",
                "view",
                "Access the security dashboard with failed login heatmaps, blocked IPs, and threat timelines.",
                "الوصول إلى لوحة الأمان مع خرائط حرارية لتسجيلات الدخول الفاشلة وعناوين IP المحظورة والجداول الزمنية للتهديدات.",
                "View Security Dashboard",
                "عرض لوحة الأمان",
                "Security Monitoring",
                RequiredFeature: "Identity.SecurityPage.Enabled"
            ),
            new PermissionDefinition(
                "security",
                "manage_settings",
                "Configure security settings such as lockout policies and IP blocking rules.",
                "تكوين إعدادات الأمان مثل سياسات القفل وقواعد حظر عناوين IP.",
                "Manage Security Settings",
                "إدارة إعدادات الأمان",
                "Security Monitoring",
                RequiredFeature: "Identity.SecurityPage.Enabled"
            ),
            // ═══ ANALYTICS (3 permissions) ═══
            new PermissionDefinition(
                "analytics",
                "view",
                "Access tenant analytics dashboard with metrics and charts for your own tenant.",
                "الوصول إلى لوحة تحليلات المستأجر مع مقاييس ورسوم بيانية لمستأجرك.",
                "View Analytics",
                "عرض التحليلات",
                "Analytics",
                RequiredFeature: "Identity.Dashboard.Enabled"
            ),
            new PermissionDefinition(
                "analytics",
                "view_children",
                "View analytics for descendant tenants in the hierarchy.",
                "عرض تحليلات المستأجرين الفرعيين في التسلسل الهرمي.",
                "View Children Analytics",
                "عرض تحليلات الأبناء",
                "Analytics",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            new PermissionDefinition(
                "analytics",
                "export",
                "Export analytics data as CSV, Excel, or PDF reports.",
                "تصدير بيانات التحليلات كتقارير CSV أو Excel أو PDF.",
                "Export Analytics",
                "تصدير التحليلات",
                "Analytics",
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled"
            ),
            // ═══ SYSTEM MANAGEMENT (2 permissions) ═══
            new PermissionDefinition(
                "system",
                "impersonate",
                "Gain emergency access to the system as a super administrator.",
                "الحصول على وصول طارئ للنظام بصفتك مدير النظام الأعلى.",
                "System Impersonation",
                "انتحال صفة النظام",
                "System Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "system",
                "manage_settings",
                "Configure global system parameters (SMTP, Security, etc.).",
                "تكوين معلمات النظام العالمية (SMTP، الأمان، وما إلى ذلك).",
                "System Settings",
                "إعدادات النظام",
                "System Management",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            // ═══ TENANT SETTINGS (2 permissions) ═══
            new PermissionDefinition(
                "tenant_settings",
                "view",
                "View configuration settings for your own tenant.",
                "عرض إعدادات التكوين الخاصة بمستأجرك.",
                "View Tenant Settings",
                "عرض إعدادات المستأجر",
                "Tenant Settings",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            new PermissionDefinition(
                "tenant_settings",
                "update",
                "Modify configuration settings for your own tenant.",
                "تعديل إعدادات التكوين الخاصة بمستأجرك.",
                "Update Tenant Settings",
                "تعديل إعدادات المستأجر",
                "Tenant Settings",
                RequiredFeature: "Tenancy.Settings.Enabled"
            ),
            // ═══ RECYCLE BIN (2 permissions) ═══
            new PermissionDefinition(
                "recycle_bin",
                "view",
                "View soft-deleted items (tenants, admins, users, roles) in the recycle bin.",
                "عرض العناصر المحذوفة مؤقتاً (المستأجرين، المسؤولين، المستخدمين، الأدوار) في سلة المحذوفات.",
                "View Recycle Bin",
                "عرض سلة المحذوفات",
                "Recycle Bin",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            new PermissionDefinition(
                "recycle_bin",
                "restore",
                "Restore soft-deleted items from the recycle bin back to active state.",
                "استعادة العناصر المحذوفة مؤقتاً من سلة المحذوفات إلى الحالة النشطة.",
                "Restore Deleted Items",
                "استعادة العناصر المحذوفة",
                "Recycle Bin",
                RequiredFeature: "Identity.RecycleBin.Enabled"
            ),
            // ═══ NOTIFICATION MANAGEMENT (4 permissions) ═══
            new PermissionDefinition(
                "notifications",
                "view",
                "View notifications and unread count.",
                "عرض الإشعارات وعدد الإشعارات غير المقروءة.",
                "View Notifications",
                "عرض الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "create",
                "Send notifications to users or groups.",
                "إرسال إشعارات للمستخدمين أو المجموعات.",
                "Send Notifications",
                "إرسال الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "update",
                "Mark notifications as read and update preferences.",
                "تحديد الإشعارات كمقروءة وتحديث التفضيلات.",
                "Update Notifications",
                "تحديث الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            new PermissionDefinition(
                "notifications",
                "delete",
                "Delete notifications permanently.",
                "حذف الإشعارات نهائياً.",
                "Delete Notifications",
                "حذف الإشعارات",
                "Notification Management",
                "Communication",
                RequiredFeature: "Communication.Notifications.Enabled"
            ),
            // ═══ MESSAGE TEMPLATES (4 permissions) ═══
            new PermissionDefinition(
                "message-templates",
                "view",
                "View email/SMS message templates.",
                "عرض قوالب رسائل البريد الإلكتروني/الرسائل القصيرة.",
                "View Templates",
                "عرض القوالب",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "create",
                "Create new message templates.",
                "إنشاء قوالب رسائل جديدة.",
                "Create Template",
                "إنشاء قالب",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "update",
                "Modify existing message templates.",
                "تعديل قوالب الرسائل الحالية.",
                "Update Template",
                "تعديل قالب",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            new PermissionDefinition(
                "message-templates",
                "delete",
                "Delete message templates.",
                "حذف قوالب الرسائل.",
                "Delete Template",
                "حذف قالب",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.EmailTemplates.Enabled"
            ),
            // ═══ MANUAL EMAILS (2 permissions) ═══
            new PermissionDefinition(
                "emails",
                "view",
                "View sent email history and search recipients.",
                "عرض سجل البريد المرسل والبحث عن المستلمين.",
                "View Emails",
                "عرض الرسائل",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
            new PermissionDefinition(
                "emails",
                "create",
                "Compose and send manual emails to admins or users.",
                "تأليف وإرسال رسائل بريد إلكتروني يدوياً للمشرفين أو المستخدمين.",
                "Send Email",
                "إرسال بريد إلكتروني",
                "Messaging",
                "Communication",
                RequiredFeature: "Communication.ManualEmails.Enabled"
            ),
            // ═══ WEBHOOK MANAGEMENT (4 permissions) ═══
            new PermissionDefinition(
                "webhooks",
                "view",
                "View webhook subscriptions, delivery logs, and available events.",
                "عرض اشتراكات الويب هوك وسجلات التسليم والأحداث المتاحة.",
                "View Webhooks",
                "عرض الويب هوك",
                "Webhooks",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "create",
                "Create new webhook subscriptions for event notifications.",
                "إنشاء اشتراكات ويب هوك جديدة لإشعارات الأحداث.",
                "Create Webhook",
                "إنشاء ويب هوك",
                "Webhooks",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "update",
                "Modify webhook subscriptions, toggle active state, rotate secrets, and send test pings.",
                "تعديل اشتراكات الويب هوك، تبديل الحالة النشطة، تدوير المفاتيح السرية، وإرسال اختبارات.",
                "Update Webhook",
                "تعديل ويب هوك",
                "Webhooks",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            new PermissionDefinition(
                "webhooks",
                "delete",
                "Delete webhook subscriptions and all associated delivery logs.",
                "حذف اشتراكات الويب هوك وجميع سجلات التسليم المرتبطة بها.",
                "Delete Webhook",
                "حذف ويب هوك",
                "Webhooks",
                "Communication",
                RequiredFeature: "Communication.Webhooks.Enabled"
            ),
            // ═══ IDENTITY PROVIDERS (4 permissions) ═══
            new PermissionDefinition(
                "identity_providers",
                "view",
                "View configured OIDC/OAuth2/SAML identity providers.",
                "عرض موفري الهوية OIDC/OAuth2/SAML المُهيأين.",
                "View Identity Providers",
                "عرض موفري الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "create",
                "Add new OIDC, OAuth2 or SAML identity provider configurations.",
                "إضافة تكوينات موفر هوية OIDC أو OAuth2 أو SAML جديدة.",
                "Create Identity Provider",
                "إنشاء موفر هوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "update",
                "Modify existing identity provider settings, credentials, and claim mappings.",
                "تعديل إعدادات موفر الهوية الحالية والبيانات الاعتمادية وتعيينات المطالبات.",
                "Update Identity Provider",
                "تعديل موفر الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            new PermissionDefinition(
                "identity_providers",
                "delete",
                "Remove an identity provider configuration.",
                "إزالة تكوين موفر الهوية.",
                "Delete Identity Provider",
                "حذف موفر الهوية",
                "SSO & Identity",
                RequiredFeature: "Identity.IdentityProviders.Enabled"
            ),
            // ═══ OAUTH APPLICATIONS (4 permissions) ═══
            new PermissionDefinition(
                "oauth_apps",
                "view",
                "View registered OAuth2 client applications and their settings.",
                "عرض تطبيقات عميل OAuth2 المسجلة وإعداداتها.",
                "View OAuth Apps",
                "عرض تطبيقات OAuth",
                "SSO & Identity"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "create",
                "Register new OAuth2 client applications and generate credentials.",
                "تسجيل تطبيقات عميل OAuth2 جديدة وإنشاء بيانات الاعتماد.",
                "Create OAuth App",
                "إنشاء تطبيق OAuth",
                "SSO & Identity"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "update",
                "Modify OAuth2 application settings, redirect URIs and scopes.",
                "تعديل إعدادات تطبيق OAuth2 وعناوين URI للإعادة التوجيه والنطاقات.",
                "Update OAuth App",
                "تعديل تطبيق OAuth",
                "SSO & Identity"
            ),
            new PermissionDefinition(
                "oauth_apps",
                "delete",
                "Delete an OAuth2 application and revoke all its issued tokens.",
                "حذف تطبيق OAuth2 وإبطال جميع الرموز المُصدَرة له.",
                "Delete OAuth App",
                "حذف تطبيق OAuth",
                "SSO & Identity"
            ),
            // ═══ THEMES (4 permissions) ═══
            new PermissionDefinition(
                "themes",
                "view",
                "View available UI themes and the active theme.",
                "عرض سمات واجهة المستخدم المتاحة والسمة النشطة.",
                "View Themes",
                "عرض السمات",
                "Customization",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "create",
                "Create and upload custom UI themes.",
                "إنشاء وتحميل سمات واجهة مستخدم مخصصة.",
                "Create Theme",
                "إنشاء سمة",
                "Customization",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "update",
                "Modify theme settings, color palettes, typography, and set the active theme.",
                "تعديل إعدادات السمة ولوحات الألوان والطباعة وتعيين السمة النشطة.",
                "Update Theme",
                "تعديل السمة",
                "Customization",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            new PermissionDefinition(
                "themes",
                "delete",
                "Remove a custom theme from the theme library.",
                "إزالة سمة مخصصة من مكتبة السمات.",
                "Delete Theme",
                "حذف السمة",
                "Customization",
                RequiredFeature: "Customization.Themes.Enabled"
            ),
            // ═══ USER MANAGEMENT (7 permissions) ═══
            new PermissionDefinition(
                "users",
                "view",
                "View the list of end-users (clients) and their basic information.",
                "عرض قائمة المستخدمين النهائيين (العملاء) ومعلوماتهم الأساسية.",
                "View Users",
                "عرض المستخدمين",
                "User Management"
            ),
            new PermissionDefinition(
                "users",
                "update",
                "Modify user account details, status, and profile information.",
                "تعديل تفاصيل حساب المستخدم والحالة ومعلومات الملف الشخصي.",
                "Update User",
                "تعديل المستخدم",
                "User Management"
            ),
            new PermissionDefinition(
                "users",
                "delete",
                "Soft-delete a user account from the system.",
                "حذف حساب مستخدم من النظام (حذف ناعم).",
                "Delete User",
                "حذف المستخدم",
                "User Management"
            ),
            new PermissionDefinition(
                "users",
                "unlock",
                "Unlock a user account that has been locked due to failed login attempts.",
                "إلغاء قفل حساب مستخدم تم قفله بسبب محاولات تسجيل دخول فاشلة.",
                "Unlock User",
                "إلغاء قفل المستخدم",
                "User Management"
            ),
            new PermissionDefinition(
                "users",
                "reset_password",
                "Force a password reset for a user account.",
                "فرض إعادة تعيين كلمة المرور لحساب المستخدم.",
                "Reset User Password",
                "إعادة تعيين كلمة مرور المستخدم",
                "User Management",
                RequiredFeature: "Identity.Users.ResetPassword.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "impersonate",
                "Log in as an end-user to perform actions on their behalf.",
                "تسجيل الدخول كمستخدم نهائي للقيام بإجراءات نيابة عنه.",
                "Impersonate User",
                "انتحال صفة مستخدم",
                "User Management",
                RequiredFeature: "Identity.Impersonation.Enabled"
            ),
            new PermissionDefinition(
                "users",
                "assign_group",
                "Assign or remove users from user groups.",
                "تعيين المستخدمين أو إزالتهم من مجموعات المستخدمين.",
                "Assign User to Group",
                "تعيين مستخدم لمجموعة",
                "User Management",
                RequiredFeature: "Identity.UserGroups.Enabled"
            ),
            // ═══ PROFILE (2 permissions) ═══
            new PermissionDefinition(
                "profile",
                "view",
                "View own admin profile, activity history, and linked accounts.",
                "عرض ملف المشرف الشخصي وسجل النشاط والحسابات المرتبطة.",
                "View Profile",
                "عرض الملف الشخصي",
                "Profile"
            ),
            new PermissionDefinition(
                "profile",
                "update",
                "Update own admin profile details, password, and notification preferences.",
                "تحديث تفاصيل ملف المشرف الشخصي وكلمة المرور وتفضيلات الإشعارات.",
                "Update Profile",
                "تعديل الملف الشخصي",
                "Profile"
            ),
            // ═══ PASSKEY MANAGEMENT (3 permissions) ═══
            new PermissionDefinition(
                "passkeys",
                "view",
                "View registered passkeys (WebAuthn credentials) for own profile.",
                "عرض مفاتيح المرور المسجلة (بيانات اعتماد WebAuthn) للملف الشخصي.",
                "View Passkeys",
                "عرض مفاتيح المرور",
                "Profile"
            ),
            new PermissionDefinition(
                "passkeys",
                "create",
                "Register new passkeys (WebAuthn/FIDO2 credentials) for own profile.",
                "تسجيل مفاتيح مرور جديدة (بيانات اعتماد WebAuthn/FIDO2) للملف الشخصي.",
                "Register Passkey",
                "تسجيل مفتاح مرور",
                "Profile"
            ),
            new PermissionDefinition(
                "passkeys",
                "delete",
                "Remove a registered passkey from own profile. Requires step-up authentication.",
                "إزالة مفتاح مرور مسجل من الملف الشخصي. يتطلب مصادقة إضافية.",
                "Remove Passkey",
                "إزالة مفتاح مرور",
                "Profile"
            ),
        }.AsReadOnly();
    }
}
