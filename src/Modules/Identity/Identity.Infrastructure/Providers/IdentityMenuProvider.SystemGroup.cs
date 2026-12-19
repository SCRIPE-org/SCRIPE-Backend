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
                // Retired customization slugs ("menus", "theme-management", "theme-gallery") are
                // soft-retired and cleared from role landing targets by
                // MenuItemSeeder.RetireLegacyCustomizationMenuItemsAsync (UX-DEC-07-C / UX-DEC-09).
                new(
                    Slug: "recycle-bin",
                    NameEn: "Recycle Bin",
                    NameAr: "سلة المحذوفات",
                    Route: "/recycle-bin",
                    Icon: "Trash2",
                    SortOrder: 1,
                    Resource: "recycle_bin",
                    FeatureFlag: "Identity.RecycleBin.Enabled"
                ),
                new(
                    Slug: "identity-providers",
                    NameEn: "Identity Providers",
                    NameAr: "موفرو الهوية",
                    Route: "/settings/identity-providers",
                    Icon: "Fingerprint",
                    SortOrder: 2,
                    Resource: "identity_providers",
                    FeatureFlag: "Identity.IdentityProviders.Enabled"
                ),
                new(
                    Slug: "oauth-apps",
                    NameEn: "OAuth Apps",
                    NameAr: "تطبيقات OAuth",
                    Route: "/settings/oauth-apps",
                    Icon: "KeyRound",
                    SortOrder: 3,
                    Resource: "oauth_apps",
                    FeatureFlag: "Identity.OAuthApps.Enabled"
                ),
                new(
                    Slug: "customizer-studio",
                    NameEn: "Customizer Studio",
                    NameAr: "استوديو التخصيص",
                    Route: "/customizer",
                    Icon: "Paintbrush",
                    SortOrder: 4,
                    Resource: "tenant_settings",
                    FeatureFlag: "Tenancy.Settings.Enabled",
                    RequiresTenantContext: true
                ),
            }.AsReadOnly()
        );
}
