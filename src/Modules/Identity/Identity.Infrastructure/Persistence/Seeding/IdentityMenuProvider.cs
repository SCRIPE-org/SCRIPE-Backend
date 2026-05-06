using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Identity module menu provider.
///
/// Declares the "admin" workspace — the primary management workspace shown
/// in the Nexus primary rail. This workspace contains all Identity, Compliance,
/// Entitlements, and System management menus.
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

    public WorkspaceDefinition Workspace => new(
        Key: "admin",
        NameEn: "Administration",
        NameAr: "الإدارة",
        Icon: "ShieldCheck",
        SortOrder: 1,
        ColorHue: 270,
        ColorChroma: 0.22
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Dashboard
            // ═══════════════════════════════════════════════════
            new(
                Slug: "dashboard-group",
                NameEn: "Dashboard",
                NameAr: "لوحة التحكم",
                Icon: "LayoutDashboard",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "dashboard", NameEn: "Overview", NameAr: "نظرة عامة",
                        Route: "/dashboard", Icon: "BarChart3", SortOrder: 1, Resource: "dashboard"),
                    new(Slug: "analytics", NameEn: "Analytics", NameAr: "التحليلات",
                        Route: "/analytics", Icon: "TrendingUp", SortOrder: 2, Resource: "analytics"),
                    new(Slug: "audit", NameEn: "Audit Log", NameAr: "سجل التدقيق",
                        Route: "/audit", Icon: "ScrollText", SortOrder: 3, Resource: "audit"),
                    new(Slug: "security", NameEn: "Security", NameAr: "الأمان",
                        Route: "/security", Icon: "ShieldCheck", SortOrder: 4, Resource: "security"),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP: Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "main-group",
                NameEn: "Management",
                NameAr: "الإدارة",
                Icon: "UserCog",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "admins", NameEn: "Admins", NameAr: "المشرفون",
                        Route: "/admins", Icon: "UserCog", SortOrder: 1, Resource: "admins"),
                    new(Slug: "users", NameEn: "Users", NameAr: "المستخدمون",
                        Route: "/users", Icon: "Users", SortOrder: 2, Resource: "users",
                        RequiresTenantContext: true),
                    new(Slug: "roles", NameEn: "Roles", NameAr: "الأدوار",
                        Route: "/roles", Icon: "Shield", SortOrder: 3, Resource: "roles"),
                    new(Slug: "user-groups", NameEn: "User Groups", NameAr: "مجموعات المستخدمين",
                        Route: "/user-groups", Icon: "Users", SortOrder: 4, Resource: "user_groups"),
                    new(Slug: "permissions", NameEn: "Permissions", NameAr: "الصلاحيات",
                        Route: "/settings/permissions", Icon: "Key", SortOrder: 5, Resource: "permissions"),
                    new(Slug: "tenants", NameEn: "Tenants", NameAr: "المستأجرون",
                        Route: "/tenants", Icon: "Building2", SortOrder: 6, Resource: "tenants"),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP: Messaging
            // ═══════════════════════════════════════════════════
            new(
                Slug: "messaging-group",
                NameEn: "Messaging",
                NameAr: "الرسائل",
                Icon: "MessageSquare",
                SortOrder: 5,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "messages", NameEn: "Messages", NameAr: "الرسائل",
                        Route: "/messages", Icon: "Mail", SortOrder: 1, Resource: "messages"),
                    new(Slug: "message-templates", NameEn: "Templates", NameAr: "القوالب",
                        Route: "/message-templates", Icon: "LayoutTemplate", SortOrder: 2,
                        Resource: "message_templates"),
                    new(Slug: "webhooks", NameEn: "Webhooks", NameAr: "الأحداث",
                        Route: "/webhooks", Icon: "Webhook", SortOrder: 3, Resource: "webhooks"),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP: System
            // ═══════════════════════════════════════════════════
            new(
                Slug: "system-group",
                NameEn: "System",
                NameAr: "النظام",
                Icon: "Settings2",
                SortOrder: 7,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "system-settings", NameEn: "Settings", NameAr: "الإعدادات",
                        Route: "/settings", Icon: "Settings", SortOrder: 1, Resource: "system_settings"),
                    new(Slug: "menus", NameEn: "Menu Manager", NameAr: "مدير القوائم",
                        Route: "/settings/menus", Icon: "Menu", SortOrder: 2, Resource: "menus"),
                    new(Slug: "customization", NameEn: "Customization", NameAr: "التخصيص",
                        Route: "/settings/customization", Icon: "Palette", SortOrder: 3,
                        Resource: "customization"),
                    new(Slug: "login-themes", NameEn: "Login Themes", NameAr: "سمات تسجيل الدخول",
                        Route: "/settings/login-themes", Icon: "Layout", SortOrder: 4,
                        Resource: "login_themes"),
                    new(Slug: "identity-providers", NameEn: "Identity Providers",
                        NameAr: "مزودو الهوية", Route: "/settings/identity-providers",
                        Icon: "Lock", SortOrder: 5, Resource: "identity_providers"),
                    new(Slug: "oauth-apps", NameEn: "OAuth Apps", NameAr: "تطبيقات OAuth",
                        Route: "/settings/oauth-apps", Icon: "Key", SortOrder: 6,
                        Resource: "oauth_apps"),
                    new(Slug: "api-keys", NameEn: "API Keys", NameAr: "مفاتيح API",
                        Route: "/api-keys", Icon: "KeySquare", SortOrder: 7, Resource: "api_keys"),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP: My Account
            // ═══════════════════════════════════════════════════
            new(
                Slug: "my-account-group",
                NameEn: "My Account",
                NameAr: "حسابي",
                Icon: "CircleUser",
                SortOrder: 8,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "profile", NameEn: "Profile", NameAr: "الملف الشخصي",
                        Route: "/profile", Icon: "User", SortOrder: 1, Resource: "profile"),
                    new(Slug: "my-sessions", NameEn: "Sessions", NameAr: "الجلسات",
                        Route: "/profile/sessions", Icon: "MonitorSmartphone", SortOrder: 2,
                        Resource: "profile"),
                    new(Slug: "notifications", NameEn: "Notifications", NameAr: "الإشعارات",
                        Route: "/notifications", Icon: "Bell", SortOrder: 3, Resource: "notifications"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
