using Core.Application.Abstractions.Seeding;

namespace Academy.Infrastructure.Providers;

public sealed class AcademyMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Academy";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "academy",
            NameEn: "Academy Operations",
            NameAr: "إدارة الأكاديميات",
            Icon: "GraduationCap",
            SortOrder: 35,
            ColorHue: 215,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Academy.Enabled",
            HomeRoute: "/academy"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ── 1. Operations Overview Group ──
            new(
                Slug: "academy-group-operations",
                NameEn: "Operations",
                NameAr: "العمليات",
                Icon: "LayoutDashboard",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-overview",
                        NameEn: "Command Center",
                        NameAr: "مركز العمليات",
                        Route: "/academy",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "academy-overview"
                    ),
                    new(
                        Slug: "academy-seasons",
                        NameEn: "Academic Seasons",
                        NameAr: "المواسم الأكاديمية",
                        Route: "/academy/seasons",
                        Icon: "CalendarRange",
                        SortOrder: 2,
                        Resource: "academy-programs"
                    ),
                    new(
                        Slug: "academy-finance",
                        NameEn: "Fees & Receivables",
                        NameAr: "الرسوم والمستحقات",
                        Route: "/academy/fees-receivables",
                        Icon: "Receipt",
                        SortOrder: 3,
                        Resource: "academy-enrollments",
                        FeatureFlag: "Academy.Enabled"
                    ),
                    new(
                        Slug: "academy-analytics",
                        NameEn: "Reports & KPIs",
                        NameAr: "التقارير والمؤشرات",
                        Route: "/academy/reports",
                        Icon: "BarChart3",
                        SortOrder: 4,
                        Resource: "academy-overview"
                    ),
                }.AsReadOnly()
            ),
            // ── 2. Athlete Lifecycle Group ──
            new(
                Slug: "academy-group-lifecycle",
                NameEn: "Athletes & Admissions",
                NameAr: "الرياضيون والقبول",
                Icon: "Users",
                Route: null,
                SortOrder: 20,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-athletes",
                        NameEn: "Athlete Directory",
                        NameAr: "دليل الرياضيين",
                        Route: "/academy/athletes",
                        Icon: "Users",
                        SortOrder: 1,
                        Resource: "academy-athletes"
                    ),
                    new(
                        Slug: "academy-trials",
                        NameEn: "Skill Trials & Evaluations",
                        NameAr: "تجارب الأداء والتقييم",
                        Route: "/academy/trials",
                        Icon: "ClipboardCheck",
                        SortOrder: 2,
                        Resource: "academy-trials"
                    ),
                    new(
                        Slug: "academy-enrollments",
                        NameEn: "Enrollments",
                        NameAr: "التسجيلات",
                        Route: "/academy/enrollments",
                        Icon: "FileCheck2",
                        SortOrder: 3,
                        Resource: "academy-enrollments"
                    ),
                }.AsReadOnly()
            ),
            // ── 3. Training Delivery Group ──
            new(
                Slug: "academy-group-delivery",
                NameEn: "Training Delivery",
                NameAr: "التدريب والتشغيل",
                Icon: "Trophy",
                Route: null,
                SortOrder: 30,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-programs",
                        NameEn: "Programs",
                        NameAr: "البرامج",
                        Route: "/academy/programs",
                        Icon: "Layers",
                        SortOrder: 1,
                        Resource: "academy-programs"
                    ),
                    new(
                        Slug: "academy-offerings",
                        NameEn: "Program Offerings",
                        NameAr: "عروض البرامج",
                        Route: "/academy/offerings",
                        Icon: "CalendarDays",
                        SortOrder: 2,
                        Resource: "academy-offerings"
                    ),
                    new(
                        Slug: "academy-groups",
                        NameEn: "Groups & Rosters",
                        NameAr: "المجموعات والقوائم",
                        Route: "/academy/groups",
                        Icon: "Users2",
                        SortOrder: 3,
                        Resource: "academy-groups"
                    ),
                    new(
                        Slug: "academy-sessions",
                        NameEn: "Session Schedule",
                        NameAr: "جدول الحصص",
                        Route: "/academy/sessions",
                        Icon: "CalendarDays",
                        SortOrder: 4,
                        Resource: "academy-sessions"
                    ),
                    new(
                        Slug: "academy-attendance",
                        NameEn: "Session Attendance",
                        NameAr: "سجل الحضور والغياب",
                        Route: "/academy/attendance",
                        Icon: "ClipboardCheck",
                        SortOrder: 5,
                        Resource: "academy-attendance"
                    ),
                }.AsReadOnly()
            ),
            // ── 4. Settings & Locations Group ──
            new(
                Slug: "academy-group-settings",
                NameEn: "Settings & Locations",
                NameAr: "الإعدادات والمواقع",
                Icon: "Settings",
                Route: null,
                SortOrder: 40,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-locations",
                        NameEn: "Training Locations",
                        NameAr: "مواقع التدريب",
                        Route: "/academy/locations",
                        Icon: "MapPin",
                        SortOrder: 1,
                        Resource: "academy-locations"
                    ),
                    new(
                        Slug: "academy-sports",
                        NameEn: "Sports Setup",
                        NameAr: "تهيئة الرياضات",
                        Route: "/academy/setup/sports",
                        Icon: "Activity",
                        SortOrder: 2,
                        Resource: "academy-programs"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
