using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// System settings, branding, theme studio, and email customization menu group.
/// </summary>
public sealed partial class IdentityMenuProvider
{
    private static MenuItemDefinition GetSystemSettingsGroup() =>
            // ═══════════════════════════════════════════════════
            //  GROUP 7: System Settings
            // ═══════════════════════════════════════════════════
            new(
                Slug: "system-group",
                NameEn: "System Settings",
                NameAr: "إعدادات النظام",
                Icon: "Settings",
                SortOrder: 7,
                Children: new List<MenuItemDefinition>
                {
                    /*
                    new(
                        Slug: "menus",
                        NameEn: "Menus",
                        NameAr: "القوائم",
                        Route: "/customization/menus",
                        Icon: "Menu",
                        SortOrder: 1,
                        Resource: "menus"
                    ),
                    */
                    new(
                        Slug: "recycle-bin",
                        NameEn: "Recycle Bin",
                        NameAr: "سلة المحذوفات",
                        Route: "/recycle-bin",
                        Icon: "Trash2",
                        SortOrder: 1,
                        Resource: "recycle_bin"
                    ),
                    new(
                        Slug: "identity-providers",
                        NameEn: "Identity Providers",
                        NameAr: "موفرو الهوية",
                        Route: "/settings/identity-providers",
                        Icon: "Fingerprint",
                        SortOrder: 2,
                        Resource: "identity_providers"
                    ),
                    new(
                        Slug: "oauth-apps",
                        NameEn: "OAuth Apps",
                        NameAr: "تطبيقات OAuth",
                        Route: "/settings/oauth-apps",
                        Icon: "KeyRound",
                        SortOrder: 3,
                        Resource: "oauth_apps"
                    ),
                    new(
                        Slug: "customizer-studio",
                        NameEn: "Customizer Studio",
                        NameAr: "استوديو التخصيص",
                        Route: "/customizer",
                        Icon: "Paintbrush",
                        SortOrder: 4,
                        Resource: "tenant_settings",
                        RequiresTenantContext: true
                    ),
                    /*
                    new(
                        Slug: "theme-management",
                        NameEn: "Themes",
                        NameAr: "السمات",
                        Route: "/customization/themes",
                        Icon: "Palette",
                        SortOrder: 7,
                        Resource: "themes"
                    ),
                    new(
                        Slug: "theme-gallery",
                        NameEn: "Theme Gallery",
                        NameAr: "معرض السمات",
                        Route: "/customization/gallery",
                        Icon: "Store",
                        SortOrder: 8,
                        Resource: "themes"
                    ),
                    */
                }.AsReadOnly()
            );
}
