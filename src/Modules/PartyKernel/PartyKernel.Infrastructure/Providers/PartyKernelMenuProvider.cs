using Core.Application.Abstractions.Seeding;

namespace PartyKernel.Infrastructure.Providers;

/// <summary>
/// PartyKernel module menu provider.
///
/// Declares an isolated workspace for PartyKernel in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "party-kernel"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class PartyKernelMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "PartyKernel";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "party-kernel",
            NameEn: "Contacts",
            NameAr: "جهات الاتصال",
            Icon: "ContactRound",
            SortOrder: 10,
            ColorHue: 54,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "PartyKernel.Access",
            HomeRoute: "/party-kernel"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP:  Contacts Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "party-kernel-group",
                NameEn: "Contacts",
                NameAr: "جهات الاتصال",
                Icon: "ContactRound",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "contacts-overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/party-kernel",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "parties"
                    ),
                    new(
                        Slug: "parties",
                        NameEn: "Directory",
                        NameAr: "دليل جهات الاتصال",
                        Route: "/party-kernel/parties",
                        Icon: "Users",
                        SortOrder: 2,
                        Resource: "parties"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
