using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Navigation menu, audit log, notification, and analytics permission declarations.
/// </summary>
public sealed partial class IdentityPermissionProvider
{
    private static IReadOnlyList<PermissionDefinition> GetMenuAuditAnalyticsPermissions() =>
        [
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
                RequiredFeature: "Identity.Dashboard.ExportReports.Enabled",
                PlatformOnly: true
            ),
            // ═══ OBSERVABILITY (1 permission) ═══
            new PermissionDefinition(
                "observability",
                "view",
                "Access platform runtime diagnostics, infrastructure health, and telemetry.",
                "الوصول إلى تشخيصات تشغيل المنصة وصحة البنية التحتية والقياس عن بعد.",
                "View Observability",
                "عرض مراقبة النظام",
                "Observability",
                RequiredFeature: "Identity.Dashboard.Enabled",
                PlatformOnly: true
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
        ];
}
