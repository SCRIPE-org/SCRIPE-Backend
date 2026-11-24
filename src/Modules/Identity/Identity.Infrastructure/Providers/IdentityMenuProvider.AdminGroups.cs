using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Core Identity, Organization, System Operations, and Security navigation menu groups.
/// </summary>
public sealed partial class IdentityMenuProvider
{
    private static IReadOnlyList<MenuItemDefinition> GetCoreAdminMenuGroups() =>
        [
            // ═══════════════════════════════════════════════════
            //  GROUP 1: Dashboard
            // ═══════════════════════════════════════════════════
            new(
                Slug: "dashboard-group",
                NameEn: "Monitoring",
                NameAr: "المراقبة",
                Icon: "LayoutDashboard",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/overview",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "dashboard.view"
                    ),
                    new(
                        Slug: "platform-health",
                        NameEn: "Health",
                        NameAr: "الصحة",
                        Route: "/platform-health",
                        Icon: "Activity",
                        SortOrder: 2,
                        Resource: "observability",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "analytics",
                        NameEn: "Tenant Analytics",
                        NameAr: "تحليلات المستأجرين",
                        Route: "/analytics",
                        Icon: "TrendingUp",
                        SortOrder: 3,
                        Resource: "analytics",
                        FeatureFlag: "Identity.Dashboard.Enabled"
                    ),
                    new(
                        Slug: "audit",
                        NameEn: "Audit Log",
                        NameAr: "سجل التدقيق",
                        Route: "/audit",
                        Icon: "ScrollText",
                        SortOrder: 4,
                        Resource: "audit",
                        FeatureFlag: "Identity.Audit.Enabled"
                    ),
                    new(
                        Slug: "security",
                        NameEn: "Security",
                        NameAr: "الأمان",
                        Route: "/security",
                        Icon: "ShieldCheck",
                        SortOrder: 5,
                        Resource: "security",
                        FeatureFlag: "Identity.SecurityPage.Enabled"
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
                        Resource: "medias.view"
                    ),
                }.AsReadOnly()
            ),
        ];
}
