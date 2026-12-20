using Core.Application.Abstractions.Seeding;

namespace WorkManagement.Infrastructure.Providers;

/// <summary>
/// Sovereign WorkManagement module menu provider.
///
/// Declares a dedicated "work-management" workspace gated solely by
/// "WorkManagement.Access" so Work Management can be packaged and enabled
/// independently of HRMS (UX-DEC-09). Existing "work-management-group" and
/// "work-items" slugs remain unchanged so MenuItemSeeder smart-sync moves
/// existing rows to the new workspace while preserving RoleMenuItem grants
/// and TenantMenuOverride records.
/// </summary>
public sealed class WorkManagementMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "WorkManagement";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "work-management",
            NameEn: "Work Management",
            NameAr: "إدارة العمل",
            Icon: "ListTodo",
            SortOrder: 11,
            ColorHue: 305,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "WorkManagement.Access",
            HomeRoute: "/work-items"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Work Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "work-management-group",
                NameEn: "Work Management",
                NameAr: "إدارة العمل",
                Icon: "ListTodo",
                SortOrder: 1,
                FeatureFlag: "WorkManagement.Access",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "work-items",
                        NameEn: "Work Items",
                        NameAr: "عناصر العمل",
                        Route: "/work-items",
                        Icon: "List",
                        SortOrder: 1,
                        Resource: "work-items",
                        FeatureFlag: "WorkManagement.Enabled"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
