using Core.Application.Abstractions.Seeding;

namespace Communication.Infrastructure.Providers;

/// <summary>
/// Communication module menu provider.
///
/// Contributes the "Communication" navigation group to the shared "admin"
/// workspace (deduplicated deterministically by WorkspaceSeeder using
/// IdentityMenuProvider as the primary owner).
///
/// WORKSPACE KEY: "admin"  |  GROUP SORT ORDER: 5
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
/// </summary>
public sealed class CommunicationMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Communication";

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
            // ═══════════════════════════════════════════════════
            //  GROUP: Communication
            // ═══════════════════════════════════════════════════
            new(
                Slug: "communication-group",
                NameEn: "Communication",
                NameAr: "الاتصالات",
                Icon: "Mail",
                SortOrder: 5,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "email-composer",
                        NameEn: "Email Composer",
                        NameAr: "محرر البريد الإلكتروني",
                        Route: "/communication/message-composer",
                        Icon: "Mail",
                        SortOrder: 1,
                        Resource: "emails"
                    ),
                    new(
                        Slug: "notifications-page",
                        NameEn: "Notification Sender",
                        NameAr: "مُرسل الإشعارات",
                        Route: "/communication/notifications",
                        Icon: "Bell",
                        SortOrder: 2,
                        Resource: "notifications"
                    ),
                    new(
                        Slug: "message-templates",
                        NameEn: "Message Templates",
                        NameAr: "قوالب الرسائل",
                        Route: "/communication/templates",
                        Icon: "FileText",
                        SortOrder: 3,
                        Resource: "message-templates"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
