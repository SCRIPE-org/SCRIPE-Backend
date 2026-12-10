using Core.Application.Abstractions.Seeding;

namespace OrganizationCore.Infrastructure.Providers;

/// <summary>
/// OrganizationCore module menu provider.
///
/// Merges into the shared "admin" workspace in the Nexus primary rail and declares
/// the Organization navigation group with the Departments page.
/// </summary>
public sealed class OrganizationCoreMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "OrganizationCore";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/overview"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "organization-group",
                NameEn: "Organization",
                NameAr: "الهيكل التنظيمي",
                Icon: "Building2",
                SortOrder: 4,
                FeatureFlag: "OrganizationCore.Access",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "organization-departments",
                        NameEn: "Departments",
                        NameAr: "الأقسام والإدارات",
                        Route: "/organization/departments",
                        Icon: "Network",
                        SortOrder: 1,
                        Resource: "departments",
                        FeatureFlag: "OrganizationCore.Access",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "organization-teams",
                        NameEn: "Teams",
                        NameAr: "الفرق",
                        Route: "/organization/teams",
                        Icon: "Users",
                        SortOrder: 2,
                        Resource: "teams",
                        FeatureFlag: "OrganizationCore.Access",
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
