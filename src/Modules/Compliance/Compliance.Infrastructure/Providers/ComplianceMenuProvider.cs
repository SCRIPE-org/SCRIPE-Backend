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
/// SLUG CANON: Slugs here are the stable natural keys used for smart-sync.
/// They MUST match the slugs in MenuItemSeeder.SeedIfEmptyAsync (the fallback)
/// so that the upsert is idempotent regardless of which path runs.
///
/// KEY NOTE: The slug for data inventory is "compliance-inventory" (NOT
/// "compliance-data-inventory") to match the original seeder. The Route is
/// /compliance/data-inventory which is the actual Next.js page path.
/// </summary>
public sealed class ComplianceMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Compliance";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "compliance",
            NameEn: "Compliance",
            NameAr: "الامتثال",
            Icon: "Scale",
            SortOrder: 6,
            ColorHue: 150,
            ColorChroma: 0.22,
            HomeRoute: "/compliance"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP 1: Compliance Overview
            // ═══════════════════════════════════════════════════
            new(
                Slug: "compliance-group",
                NameEn: "Compliance Overview",
                NameAr: "نظرة عامة على الامتثال",
                Icon: "Scale",
                SortOrder: 1,
                FeatureFlag: "Compliance.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "compliance-dashboard",
                        NameEn: "Compliance Dashboard",
                        NameAr: "لوحة الامتثال",
                        Route: "/compliance",
                        Icon: "ClipboardCheck",
                        SortOrder: 1,
                        Resource: "compliance_dashboard",
                        FeatureFlag: "Compliance.Enabled"
                    ),
                    new(
                        Slug: "compliance-reports",
                        NameEn: "Compliance Reports",
                        NameAr: "تقارير الامتثال",
                        Route: "/compliance/reports",
                        Icon: "FileText",
                        SortOrder: 2,
                        Resource: "compliance_reports",
                        FeatureFlag: "Compliance.Reports.Enabled"
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 2: Privacy Operations
            // ═══════════════════════════════════════════════════
            new(
                Slug: "compliance-privacy-group",
                NameEn: "Privacy Operations",
                NameAr: "عمليات الخصوصية",
                Icon: "ShieldAlert",
                SortOrder: 2,
                FeatureFlag: "Compliance.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "compliance-dsr",
                        NameEn: "Data Subject Requests",
                        NameAr: "طلبات أصحاب البيانات",
                        Route: "/compliance/dsr",
                        Icon: "ShieldAlert",
                        SortOrder: 1,
                        Resource: "compliance_dsr",
                        FeatureFlag: "Compliance.Dsr.Enabled"
                    ),
                    new(
                        Slug: "compliance-consent",
                        NameEn: "Consent Management",
                        NameAr: "إدارة الموافقة",
                        Route: "/compliance/consent",
                        Icon: "FileStack",
                        SortOrder: 2,
                        Resource: "compliance_consent",
                        FeatureFlag: "Compliance.ConsentManagement.Enabled"
                    ),
                    new(
                        Slug: "compliance-inventory",
                        NameEn: "Data Inventory",
                        NameAr: "مخزون البيانات",
                        Route: "/compliance/data-inventory",
                        Icon: "Database",
                        SortOrder: 3,
                        Resource: "compliance_data_inventory",
                        FeatureFlag: "Compliance.DataInventory.Enabled"
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 3: Governance & Policies
            // ═══════════════════════════════════════════════════
            new(
                Slug: "compliance-governance-group",
                NameEn: "Governance & Policies",
                NameAr: "الحوكمة والسياسات",
                Icon: "FileText",
                SortOrder: 3,
                FeatureFlag: "Compliance.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "compliance-retention",
                        NameEn: "Retention Policies",
                        NameAr: "سياسات الاحتفاظ بالبيانات",
                        Route: "/compliance/retention",
                        Icon: "Clock",
                        SortOrder: 1,
                        Resource: "compliance_retention",
                        FeatureFlag: "Compliance.Retention.Enabled"
                    ),
                    new(
                        Slug: "compliance-regulations",
                        NameEn: "Regulations",
                        NameAr: "اللوائح والأطر",
                        Route: "/compliance/regulations",
                        Icon: "BookOpen",
                        SortOrder: 2,
                        Resource: "compliance_regulations",
                        FeatureFlag: "Compliance.Enabled"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
