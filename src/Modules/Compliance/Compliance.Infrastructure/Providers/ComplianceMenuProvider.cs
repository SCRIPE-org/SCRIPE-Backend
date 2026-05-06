using Core.Application.Abstractions.Seeding;

namespace Compliance.Infrastructure.Providers;

/// <summary>
/// Compliance module menu provider.
///
/// Contributes Compliance-specific navigation groups to the "admin" workspace
/// (same workspace as Identity and Entitlements). The WorkspaceSeeder
/// de-duplicates by Key, so all three providers safely share WorkspaceKey = "admin".
///
/// WORKSPACE KEY: "admin"  |  SORT ORDER: 6 (after Identity groups)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
/// </summary>
public sealed class ComplianceMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Compliance";

    public WorkspaceDefinition Workspace => new(
        Key: "admin",
        NameEn: "Administration",
        NameAr: "الإدارة",
        Icon: "ShieldCheck",
        SortOrder: 1,
        ColorHue: 270,
        ColorChroma: 0.22
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Compliance
            // ═══════════════════════════════════════════════════
            new(
                Slug: "compliance-group",
                NameEn: "Compliance",
                NameAr: "الامتثال",
                Icon: "ShieldCheck",
                SortOrder: 6,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "compliance-dashboard", NameEn: "Dashboard", NameAr: "لوحة التحكم",
                        Route: "/compliance", Icon: "LayoutDashboard", SortOrder: 1,
                        Resource: "compliance_dashboard"),
                    new(Slug: "compliance-regulations", NameEn: "Regulations", NameAr: "اللوائح",
                        Route: "/compliance/regulations", Icon: "BookOpen", SortOrder: 2,
                        Resource: "compliance_regulations"),
                    new(Slug: "compliance-consent", NameEn: "Consent", NameAr: "الموافقة",
                        Route: "/compliance/consent", Icon: "CheckSquare", SortOrder: 3,
                        Resource: "compliance_consent"),
                    new(Slug: "compliance-dsr", NameEn: "Data Requests", NameAr: "طلبات البيانات",
                        Route: "/compliance/dsr", Icon: "FileSearch", SortOrder: 4,
                        Resource: "compliance_dsr"),
                    new(Slug: "compliance-retention", NameEn: "Retention Policies",
                        NameAr: "سياسات الاحتفاظ",
                        Route: "/compliance/retention", Icon: "Clock", SortOrder: 5,
                        Resource: "compliance_retention"),
                    new(Slug: "compliance-data-inventory", NameEn: "Data Inventory",
                        NameAr: "مخزون البيانات",
                        Route: "/compliance/data-inventory", Icon: "Database", SortOrder: 6,
                        Resource: "compliance_data_inventory"),
                    new(Slug: "compliance-reports", NameEn: "Reports", NameAr: "التقارير",
                        Route: "/compliance/reports", Icon: "FileBarChart", SortOrder: 7,
                        Resource: "compliance_reports"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
