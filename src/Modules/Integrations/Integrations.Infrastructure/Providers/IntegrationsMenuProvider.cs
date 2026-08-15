using Core.Application.Abstractions.Seeding;

namespace Integrations.Infrastructure.Providers;

/// <summary>
/// Integrations module menu provider.
///
/// Declares an isolated workspace for Integrations in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "integrations"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class IntegrationsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Integrations";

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
            //  GROUP: Integrations
            // ═══════════════════════════════════════════════════
            new(
                Slug: "integrations-group",
                NameEn: "Integrations",
                NameAr: "التكاملات",
                Icon: "Plug",
                SortOrder: 6,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "webhooks",
                        NameEn: "Webhooks",
                        NameAr: "الويب هوك",
                        Route: "/integrations/webhooks",
                        Icon: "Webhook",
                        SortOrder: 1,
                        Resource: "webhooks"
                    ),
                    new(
                        Slug: "apikeys",
                        NameEn: "API Keys",
                        NameAr: "مفاتيح API",
                        Route: "/integrations/apikeys",
                        Icon: "Key",
                        SortOrder: 2,
                        Resource: "apikeys",
                        // ApiKey.TenantId is non-nullable and CreateApiKeyCommand requires a
                        // tenant -- there is no platform-level API key concept in this model.
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
