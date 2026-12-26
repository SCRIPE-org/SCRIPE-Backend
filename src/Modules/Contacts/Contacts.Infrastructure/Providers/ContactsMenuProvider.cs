using Core.Application.Abstractions.Seeding;

namespace Contacts.Infrastructure.Providers;

/// <summary>
/// Contacts module menu provider.
///
/// Declares an isolated workspace for Contacts in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "contacts"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class ContactsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Contacts";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "contacts",
            NameEn: "Contacts",
            NameAr: "جهات الاتصال",
            Icon: "ContactRound",
            SortOrder: 10,
            ColorHue: 54,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Contacts.Access",
            HomeRoute: "/contacts"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP:  Contacts Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "contacts-group",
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
                        Route: "/contacts",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "contacts"
                    ),
                    new(
                        Slug: "contacts-directory",
                        NameEn: "Directory",
                        NameAr: "دليل جهات الاتصال",
                        Route: "/contacts/directory",
                        Icon: "Users",
                        SortOrder: 2,
                        Resource: "contacts"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
