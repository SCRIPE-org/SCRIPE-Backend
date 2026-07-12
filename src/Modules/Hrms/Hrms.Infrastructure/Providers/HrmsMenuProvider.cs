using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Hrms module menu provider.
///
/// Declares an isolated workspace for Hrms in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "hrms"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class HrmsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Hrms";

    public WorkspaceDefinition Workspace => new(
        Key: "hrms",
        NameEn: "Hrms",
        NameAr: "Hrms",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 179,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "Hrms.Access"
        ,
        HomeRoute: "/hrms"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Hrm Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "hrms-group",
                NameEn: "Hrms",
                NameAr: "Hrms",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "staff-availabilities", NameEn: "StaffAvailabilities",
                        NameAr: "StaffAvailabilities",
                        Route: "/staff-availabilities", Icon: "List", SortOrder: 5,
                        Resource: "staff-availabilities"),
                    new(Slug: "certifications", NameEn: "Certifications",
                        NameAr: "Certifications",
                        Route: "/certifications", Icon: "List", SortOrder: 5,
                        Resource: "certifications"),
                    new(Slug: "qualifications", NameEn: "Qualifications",
                        NameAr: "Qualifications",
                        Route: "/qualifications", Icon: "List", SortOrder: 5,
                        Resource: "qualifications"),
                    new(Slug: "staff-competencies", NameEn: "StaffCompetencies",
                        NameAr: "StaffCompetencies",
                        Route: "/staff-competencies", Icon: "List", SortOrder: 5,
                        Resource: "staff-competencies"),
                    new(Slug: "staff-assignments", NameEn: "StaffAssignments",
                        NameAr: "StaffAssignments",
                        Route: "/staff-assignments", Icon: "List", SortOrder: 5,
                        Resource: "staff-assignments"),
                    new(Slug: "employment-records", NameEn: "EmploymentRecords",
                        NameAr: "EmploymentRecords",
                        Route: "/employment-records", Icon: "List", SortOrder: 5,
                        Resource: "employment-records"),
                    new(Slug: "staff-members", NameEn: "StaffMembers",
                        NameAr: "StaffMembers",
                        Route: "/staff-members", Icon: "List", SortOrder: 5,
                        Resource: "staff-members"),
                    new(Slug: "hrms", NameEn: "Hrms",
                        NameAr: "Hrms",
                        Route: "/hrms", Icon: "List", SortOrder: 1,
                        Resource: "staff-members"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
