using Core.Application.Abstractions.Seeding;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// CRM module menu provider.
///
/// Declares an isolated workspace for CRM in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "crm"  |  SORT ORDER: 10
/// </summary>
public sealed class CRMMenuProvider : IModuleMenuProvider
{
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    /// <summary>
    /// Dedicated primary rail workspace definition for CRM operations (SortOrder 10, Hue 249).
    /// </summary>
    public WorkspaceDefinition Workspace =>
        new(
            Key: "crm",
            NameEn: "CRM",
            NameAr: "إدارة علاقات العملاء",
            Icon: "LayoutGrid",
            SortOrder: 10,
            ColorHue: 249,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "CRM.Enabled",
            HomeRoute: "/crm"
        );

    /// <summary>
    /// Returns the hierarchical secondary-rail menu items for CRM operations.
    /// </summary>
    /// <returns>Collection of menu item definitions.</returns>
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "crm-group",
                NameEn: "CRM Operations",
                NameAr: "عمليات إدارة العملاء",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "crm-overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/crm",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "crm.overview.read"
                    ),
                    new(
                        Slug: "crm-leads",
                        NameEn: "Leads",
                        NameAr: "العملاء المحتملون",
                        Route: "/crm/leads",
                        Icon: "UserPlus",
                        SortOrder: 2,
                        Resource: "crm.leads.read"
                    ),
                    new(
                        Slug: "crm-opportunities",
                        NameEn: "Opportunities",
                        NameAr: "الفرص التجارية",
                        Route: "/crm/opportunities",
                        Icon: "Briefcase",
                        SortOrder: 3,
                        Resource: "crm.opportunities.read"
                    ),
                    new(
                        Slug: "crm-accounts",
                        NameEn: "Accounts",
                        NameAr: "الحسابات التجارية",
                        Route: "/crm/accounts",
                        Icon: "Building2",
                        SortOrder: 4,
                        Resource: "crm.accounts.read"
                    ),
                    new(
                        Slug: "crm-contacts",
                        NameEn: "Contacts",
                        NameAr: "جهات الاتصال",
                        Route: "/crm/contacts",
                        Icon: "Users",
                        SortOrder: 5,
                        Resource: "crm.contacts.read"
                    ),
                    new(
                        Slug: "crm-activities",
                        NameEn: "Activities",
                        NameAr: "الأنشطة والجدول الزمني",
                        Route: "/crm/activities",
                        Icon: "Clock",
                        SortOrder: 6,
                        Resource: "crm.activities.read"
                    ),
                    new(
                        Slug: "crm-pipelines",
                        NameEn: "Pipelines",
                        NameAr: "مسارات المبيعات",
                        Route: "/crm/pipelines",
                        Icon: "GitFork",
                        SortOrder: 7,
                        Resource: "crm.pipelines.read"
                    ),
                    new(
                        Slug: "crm-reports",
                        NameEn: "Reports",
                        NameAr: "التقارير والتحليلات",
                        Route: "/crm/reports",
                        Icon: "BarChart3",
                        SortOrder: 8,
                        Resource: "crm.reports.read"
                    ),
                    new(
                        Slug: "crm-settings",
                        NameEn: "Settings",
                        NameAr: "الإعدادات",
                        Route: "/crm/settings",
                        Icon: "Settings",
                        SortOrder: 9,
                        Resource: "crm.settings.manage"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
