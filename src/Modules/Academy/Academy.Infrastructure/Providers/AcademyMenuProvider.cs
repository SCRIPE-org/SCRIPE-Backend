using Core.Application.Abstractions.Seeding;

namespace Academy.Infrastructure.Providers;

/// <summary>
/// Sovereign Academy module menu provider.
/// Declares the isolated "academy" workspace in the Nexus navigation rail,
/// gated by FeatureFlag = "Academy.Enabled".
/// </summary>
public sealed class AcademyMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Academy";

    public WorkspaceDefinition Workspace => new(
        Key: "academy",
        NameEn: "Academy",
        NameAr: "الأكاديمية",
        Icon: "GraduationCap",
        SortOrder: 25,
        ColorHue: 155,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly,
        FeatureFlag: "Academy.Enabled",
        HomeRoute: "/academy"
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ── 1. Operations & Command Center ──
            new(
                Slug: "academy-group-operations",
                NameEn: "Command Center",
                NameAr: "مركز العمليات",
                Icon: "LayoutDashboard",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-overview",
                        NameEn: "Today / Operations",
                        NameAr: "عمليات اليوم",
                        Route: "/academy",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "academy-overview"
                    ),
                }.AsReadOnly()
            ),

            // ── 2. Intake & Rosters Group ──
            new(
                Slug: "academy-group-intake",
                NameEn: "Intake & Families",
                NameAr: "الاستقبال والتسجيل",
                Icon: "UserPlus",
                Route: null,
                SortOrder: 20,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "academy-athletes",
                        NameEn: "Athletes & Families",
                        NameAr: "الرياضيون والعائلات",
                        Route: "/academy/athletes",
                        Icon: "Users",
                        SortOrder: 1,
                        Resource: "academy-enrollments"
                    ),
                    new(
                        Slug: "academy-trials",
                        NameEn: "Trials & Evaluations",
                        NameAr: "التجارب والتقييمات",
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
                        NameEn: "Programs & Offerings",
                        NameAr: "البرامج والعروض",
                        Route: "/academy/programs",
                        Icon: "Layers",
                        SortOrder: 1,
                        Resource: "academy-programs"
                    ),
                    new(
                        Slug: "academy-groups",
                        NameEn: "Groups & Rosters",
                        NameAr: "المجموعات والقوائم",
                        Route: "/academy/groups",
                        Icon: "Users2",
                        SortOrder: 2,
                        Resource: "academy-groups"
                    ),
                    new(
                        Slug: "academy-sessions",
                        NameEn: "Schedule & Sessions",
                        NameAr: "الجدول والحصص",
                        Route: "/academy/sessions",
                        Icon: "CalendarDays",
                        SortOrder: 3,
                        Resource: "academy-sessions"
                    ),
                    new(
                        Slug: "academy-attendance",
                        NameEn: "Attendance Register",
                        NameAr: "سجل الحضور",
                        Route: "/academy/attendance",
                        Icon: "CheckSquare",
                        SortOrder: 4,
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
                        Slug: "academy-assessments",
                        NameEn: "Skill Benchmarks",
                        NameAr: "معايير المهارات",
                        Route: "/academy/assessments",
                        Icon: "Award",
                        SortOrder: 2,
                        Resource: "academy-assessments"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
