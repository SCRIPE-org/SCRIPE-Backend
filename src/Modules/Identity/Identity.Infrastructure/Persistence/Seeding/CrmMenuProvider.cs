using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// CRM module menu provider — declares the "crm" workspace in the primary rail.
///
/// WORKSPACE KEY: "crm"  |  TYPE: Module  |  SORT ORDER: 10
/// COLOR: OKLCH hue 200 (sky blue) — aligns with CRM conventions
///
/// ⚠️  PROTOTYPE / PLACEHOLDER
/// These menu items are static placeholders to validate the workspace navigation
/// mechanism. The routes won't resolve in the frontend until the CRM backend
/// module and frontend pages are implemented.
///
/// When the real CRM module is built:
///   1. Move this provider into CRM.Infrastructure/Persistence/Seeding/
///   2. Add real permissions via a CrmPermissionProvider
///   3. Wire CRM backend routes, controllers, and frontend pages
/// </summary>
public sealed class CrmMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CRM";

    public WorkspaceDefinition Workspace => new(
        Key: "crm",
        NameEn: "CRM",
        NameAr: "إدارة العملاء",
        Icon: "Users",
        SortOrder: 10,
        ColorHue: 200,
        ColorChroma: 0.20,
        Type: WorkspaceType.Module
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP 1: Overview
            // ═══════════════════════════════════════════════════
            new(
                Slug: "crm-overview-group",
                NameEn: "Overview",
                NameAr: "نظرة عامة",
                Icon: "LayoutDashboard",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "crm-dashboard", NameEn: "Dashboard", NameAr: "لوحة التحكم",
                        Route: "/crm", Icon: "BarChart3", SortOrder: 1),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP 2: People
            // ═══════════════════════════════════════════════════
            new(
                Slug: "crm-people-group",
                NameEn: "People",
                NameAr: "الأشخاص",
                Icon: "Users",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "crm-contacts", NameEn: "Contacts", NameAr: "جهات الاتصال",
                        Route: "/crm/contacts", Icon: "Contact", SortOrder: 1),
                    new(Slug: "crm-companies", NameEn: "Companies", NameAr: "الشركات",
                        Route: "/crm/companies", Icon: "Building2", SortOrder: 2),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP 3: Sales Pipeline
            // ═══════════════════════════════════════════════════
            new(
                Slug: "crm-sales-group",
                NameEn: "Sales",
                NameAr: "المبيعات",
                Icon: "TrendingUp",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "crm-deals", NameEn: "Deals", NameAr: "الصفقات",
                        Route: "/crm/deals", Icon: "Handshake", SortOrder: 1),
                    new(Slug: "crm-pipeline", NameEn: "Pipeline", NameAr: "خط المبيعات",
                        Route: "/crm/pipeline", Icon: "GitBranch", SortOrder: 2),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP 4: Activities
            // ═══════════════════════════════════════════════════
            new(
                Slug: "crm-activities-group",
                NameEn: "Activities",
                NameAr: "الأنشطة",
                Icon: "CalendarDays",
                SortOrder: 4,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "crm-activities", NameEn: "Activities", NameAr: "الأنشطة",
                        Route: "/crm/activities", Icon: "CalendarDays", SortOrder: 1),
                    new(Slug: "crm-tasks", NameEn: "Tasks", NameAr: "المهام",
                        Route: "/crm/tasks", Icon: "CheckSquare", SortOrder: 2),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
