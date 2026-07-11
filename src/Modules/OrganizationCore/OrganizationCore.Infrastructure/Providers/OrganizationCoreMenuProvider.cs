using Core.Application.Abstractions.Seeding;

namespace OrganizationCore.Infrastructure.Providers;

/// <summary>
/// OrganizationCore module menu provider.
///
/// Declares an isolated workspace for OrganizationCore in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "organization-core"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class OrganizationCoreMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "OrganizationCore";

    public WorkspaceDefinition Workspace => new(
        Key: "organization-core",
        NameEn: "Organization",
        NameAr: "الهيكل التنظيمي",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 236,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "OrganizationCore.Access"
        ,
        HomeRoute: "/organizationcore"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP:  Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "organization-core-group",
                NameEn: "Organization",
                NameAr: "الهيكل التنظيمي",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "legal-entities", NameEn: "Legal Entities",
                        NameAr: "الكيانات القانونية",
                        Route: "/legal-entities", Icon: "List", SortOrder: 1,
                        Resource: "legal-entities"),
                    new(Slug: "business-units", NameEn: "Business Units",
                        NameAr: "وحدات الأعمال",
                        Route: "/business-units", Icon: "List", SortOrder: 2,
                        Resource: "business-units"),
                    new(Slug: "branches", NameEn: "Branches",
                        NameAr: "الفروع",
                        Route: "/branches", Icon: "List", SortOrder: 3,
                        Resource: "branches"),
                    new(Slug: "sites", NameEn: "Sites",
                        NameAr: "المواقع",
                        Route: "/sites", Icon: "List", SortOrder: 4,
                        Resource: "sites"),
                    new(Slug: "departments", NameEn: "Departments",
                        NameAr: "الأقسام",
                        Route: "/departments", Icon: "List", SortOrder: 5,
                        Resource: "departments"),
                    new(Slug: "teams", NameEn: "Teams",
                        NameAr: "الفرق",
                        Route: "/teams", Icon: "List", SortOrder: 6,
                        Resource: "teams"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
