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

    public WorkspaceDefinition Workspace => new(
        Key: "party-kernel",
        NameEn: "Parties",
        NameAr: "الأطراف",
        Icon: "LayoutGrid",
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
            //  GROUP:  Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "party-kernel-group",
                NameEn: "Parties",
                NameAr: "الأطراف",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "parties", NameEn: "Parties",
                        NameAr: "الأطراف",
                        Route: "/party-kernel/parties", Icon: "List", SortOrder: 1,
                        Resource: "parties"),
                    new(Slug: "party-people", NameEn: "Party People",
                        NameAr: "أطراف الأفراد",
                        Route: "/party-kernel/party-people", Icon: "List", SortOrder: 2,
                        Resource: "party-people"),
                    new(Slug: "party-organizations", NameEn: "Party Organizations",
                        NameAr: "أطراف المؤسسات",
                        Route: "/party-kernel/party-organizations", Icon: "List", SortOrder: 3,
                        Resource: "party-organizations"),
                    new(Slug: "party-roles", NameEn: "Party Roles",
                        NameAr: "أدوار الأطراف",
                        Route: "/party-kernel/party-roles", Icon: "List", SortOrder: 4,
                        Resource: "party-roles"),
                    new(Slug: "party-relationships", NameEn: "Party Relationships",
                        NameAr: "علاقات الأطراف",
                        Route: "/party-kernel/party-relationships", Icon: "List", SortOrder: 5,
                        Resource: "party-relationships"),
                    new(Slug: "contact-points", NameEn: "Contact Points",
                        NameAr: "نقاط الاتصال",
                        Route: "/party-kernel/contact-points", Icon: "List", SortOrder: 6,
                        Resource: "contact-points"),
                    new(Slug: "merge-candidates", NameEn: "Merge Candidates",
                        NameAr: "مرشحو الدمج",
                        Route: "/party-kernel/merge-candidates", Icon: "List", SortOrder: 7,
                        Resource: "merge-candidates"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
