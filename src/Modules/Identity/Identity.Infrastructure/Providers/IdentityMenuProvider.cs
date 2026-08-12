// FILE-EXCEPTION: file length
using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Identity module menu provider.
///
/// Declares the "admin" workspace — the primary management workspace shown
/// in the Nexus primary rail. This workspace contains all Identity, Messaging,
/// System, and My-Account management menus.
///
/// WORKSPACE KEY: "admin"  |  SORT ORDER: 1 (appears first in the primary rail)
/// COLOR: OKLCH hue 270 (violet) — professional admin palette
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (if IsSystem = false on the MenuItem entity).
///
/// OTHER MODULES SHARING THIS WORKSPACE:
///   ComplianceMenuProvider, EntitlementsMenuProvider → same Key = "admin"
///   The WorkspaceSeeder de-duplicates by Key; all three contribute their
///   own groups/items to the same workspace secondary rail.
/// </summary>
public sealed class IdentityMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Identity";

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
            //  GROUP 1: Dashboard
            // ═══════════════════════════════════════════════════
            new(
                Slug: "dashboard-group",
                NameEn: "Dashboard",
                NameAr: "لوحة التحكم",
                Icon: "LayoutDashboard",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "home",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/overview",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "dashboard"
                    ),
                    new(
                        Slug: "dashboard",
                        NameEn: "System Dashboard",
                        NameAr: "لوحة مراقبة النظام",
                        Route: "/dashboard",
                        Icon: "BarChart3",
                        SortOrder: 2,
                        Resource: "dashboard"
                    ),
                    new(
                        Slug: "analytics",
                        NameEn: "Analytics",
                        NameAr: "التحليلات",
                        Route: "/analytics",
                        Icon: "TrendingUp",
                        SortOrder: 3,
                        Resource: "analytics"
                    ),
                    new(
                        Slug: "audit",
                        NameEn: "Audit Log",
                        NameAr: "سجل التدقيق",
                        Route: "/audit",
                        Icon: "ScrollText",
                        SortOrder: 4,
                        Resource: "audit"
                    ),
                    new(
                        Slug: "security",
                        NameEn: "Security",
                        NameAr: "الأمان",
                        Route: "/security",
                        Icon: "ShieldCheck",
                        SortOrder: 5,
                        Resource: "security"
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 2: Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "main-group",
                NameEn: "Management",
                NameAr: "الإدارة",
                Icon: "UserCog",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "admins",
                        NameEn: "Admins",
                        NameAr: "المشرفون",
                        Route: "/admins",
                        Icon: "UserCog",
                        SortOrder: 1,
                        Resource: "admins"
                    ),
                    new(
                        Slug: "users",
                        NameEn: "Users",
                        NameAr: "المستخدمون",
                        Route: "/users",
                        Icon: "Users",
                        SortOrder: 2,
                        Resource: "users",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "roles",
                        NameEn: "Roles",
                        NameAr: "الأدوار",
                        Route: "/roles",
                        Icon: "Shield",
                        SortOrder: 3,
                        Resource: "roles"
                    ),
                    new(
                        Slug: "user-groups",
                        NameEn: "User Groups",
                        NameAr: "مجموعات المستخدمين",
                        Route: "/user-groups",
                        Icon: "Users",
                        SortOrder: 4,
                        Resource: "user_groups"
                    ),
                    new(
                        Slug: "permissions",
                        NameEn: "Permissions",
                        NameAr: "الصلاحيات",
                        Route: "/settings/permissions",
                        Icon: "Key",
                        SortOrder: 5,
                        Resource: "permissions"
                    ),
                    new(
                        Slug: "tenants",
                        NameEn: "Tenants",
                        NameAr: "المستأجرون",
                        Route: "/tenants",
                        Icon: "Building2",
                        SortOrder: 6,
                        Resource: "tenants",
                        // The tenant list/management screen is platform-management by
                        // nature -- GetTenantsQueryHandler filters by an explicit
                        // ParentTenantId param and permission-scoped accessible-tenant-ids,
                        // never by "current drilled-into tenant" the way tenant-scoped
                        // screens do. A SuperAdmin drilled into Tenant A should not see the
                        // global tenant list in that tenant's nav.
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 10: Media Library
            // ═══════════════════════════════════════════════════
            new(
                Slug: "media-group",
                NameEn: "Media Library",
                NameAr: "مكتبة الوسائط",
                Icon: "FolderTree",
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "media",
                        NameEn: "Media Library",
                        NameAr: "مكتبة الوسائط",
                        Route: "/media",
                        Icon: "FolderTree",
                        SortOrder: 1,
                        Resource: "media"
                    )
                }.AsReadOnly()
            ),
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
            ),
            // ═══════════════════════════════════════════════════
            //  NOTE: Module workspaces are registered as separate
            //  IModuleMenuProvider implementations. They appear as
            //  individual icons in the primary rail.
            // ═══════════════════════════════════════════════════
            // ═══════════════════════════════════════════════════
            //  GROUP 8: My Account (Tenant Self-Service)
            // ═══════════════════════════════════════════════════
            new(
                Slug: "my-account-group",
                NameEn: "My Account",
                NameAr: "حسابي",
                Icon: "Wallet",
                SortOrder: 8,
                // No RequiresTenantContext here (deliberately, not an oversight): every
                // admin -- tenant or platform, no tenant context or drilled-in -- has their
                // own profile/sessions/notifications to manage. The 9 genuinely tenant-only
                // billing self-service children below (my-subscription, tenant-plans, etc.)
                // are each individually flagged RequiresTenantContext, so removing it from
                // this group header only changes visibility for profile/my-sessions/
                // notifications, which had no flag of their own and relied entirely on the
                // parent's (until now, this made them wrongly invisible to a SuperAdmin
                // with no tenant context, AND created a menu-tree-vs-route-list divergence
                // since the flat route handler doesn't cascade a parent's flag to children).
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "profile",
                        NameEn: "Profile",
                        NameAr: "الملف الشخصي",
                        Route: "/profile",
                        Icon: "User",
                        SortOrder: 1,
                        Resource: "profile"
                    ),
                    new(
                        Slug: "my-sessions",
                        NameEn: "Sessions",
                        NameAr: "الجلسات",
                        // ProfileSettingsView (the single view /profile renders) covers
                        // sessions as an in-page section -- there is no separate
                        // /profile/sessions route (F-24, Stage 2.8).
                        Route: "/profile",
                        Icon: "MonitorSmartphone",
                        SortOrder: 2,
                        Resource: "profile"
                    ),
                    new(
                        Slug: "notifications",
                        NameEn: "Notifications",
                        NameAr: "الإشعارات",
                        // Same as above -- ProfileSettingsView covers notifications
                        // in-page, no separate /profile/notifications route (F-24).
                        Route: "/profile",
                        Icon: "Bell",
                        SortOrder: 3,
                        Resource: "notifications"
                    ),
                    new(
                        Slug: "my-subscription",
                        NameEn: "My Subscription",
                        NameAr: "اشتراكي",
                        Route: "/my-subscription",
                        Icon: "CreditCard",
                        SortOrder: 4,
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "my-stripe-account",
                        NameEn: "My Payment Account",
                        NameAr: "حساب الدفع الخاص بي",
                        Route: "/my-stripe-account",
                        Icon: "Landmark",
                        SortOrder: 5,
                        Resource: "tenant_stripe_connect",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "my-payment-methods",
                        NameEn: "Payment Methods",
                        NameAr: "طرق الدفع",
                        Route: "/my-payment-methods",
                        Icon: "Wallet",
                        SortOrder: 6,
                        Resource: "tenant_payment_gateways",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "tenant-plans",
                        NameEn: "Tenant Plans",
                        NameAr: "خطط المستأجر",
                        Route: "/entitlements/tenant-plans",
                        Icon: "LayoutList",
                        SortOrder: 7,
                        Resource: "tenant_plans",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "user-subscriptions",
                        NameEn: "User Subscriptions",
                        NameAr: "اشتراكات المستخدمين",
                        Route: "/entitlements/user-subscriptions",
                        Icon: "UserCheck",
                        SortOrder: 8,
                        Resource: "user_subscriptions",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "tenant-feature-definitions",
                        NameEn: "Feature Definitions",
                        NameAr: "تعريفات الميزات",
                        Route: "/entitlements/tenant-feature-definitions",
                        Icon: "ToggleRight",
                        SortOrder: 9,
                        Resource: "tenant_feature_definitions",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "payouts",
                        NameEn: "Payouts",
                        NameAr: "المدفوعات",
                        Route: "/entitlements/payouts",
                        Icon: "Landmark",
                        SortOrder: 10,
                        Resource: "billing",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "tenant-settings",
                        NameEn: "Tenant Settings",
                        NameAr: "إعدادات المستأجر",
                        Route: "/customization/branding",
                        Icon: "Building",
                        SortOrder: 11,
                        Resource: "tenant_settings",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "my-plan",
                        NameEn: "My Plan",
                        NameAr: "خطتي",
                        Route: "/my-plan",
                        Icon: "BadgeCheck",
                        SortOrder: 12,
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
