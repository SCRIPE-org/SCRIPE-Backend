using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Menu item seeder — seed-once strategy.
/// Only seeds if the MenuItems table is completely empty.
/// Menus have full CRUD operations, so we don't re-seed deleted items.
///
/// Menu Structure (9 groups):
///   1. Dashboard & Monitoring
///   2. Identity & Access
///   3. Tenancy
///   4. Customization
///   5. Entitlements & Billing
///   6. Messaging & Communication
///   7. Compliance & Governance
///   8. Ecosystem
///   9. System & Configuration
/// </summary>
public static class MenuItemSeeder
{
    public static async Task SeedIfEmptyAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.MenuItems.AnyAsync(ct))
            return;

        logger.LogInformation("Seeding menu items (9-group structure)...");

        // ── Parent group IDs ──
        var dashboardGroupId     = Guid.NewGuid();
        var identityGroupId      = Guid.NewGuid();
        var tenancyGroupId       = Guid.NewGuid();
        var customizationGroupId = Guid.NewGuid();
        var entitlementsGroupId  = Guid.NewGuid();
        var messagingGroupId     = Guid.NewGuid();
        var complianceGroupId    = Guid.NewGuid();
        var ecosystemGroupId     = Guid.NewGuid();
        var systemGroupId        = Guid.NewGuid();

        var menuItems = new List<MenuItem>
        {
            // ═══════════════════════════════════════════════════
            //  1. DASHBOARD & MONITORING
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = dashboardGroupId,
                Slug = "dashboard-group",
                NameEn = "Dashboard & Monitoring",
                NameAr = "لوحة التحكم والمراقبة",
                Href = null,
                Icon = "LayoutDashboard",
                Order = 1,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "dashboard",
                NameEn = "Overview",
                NameAr = "نظرة عامة",
                Href = "/dashboard",
                Icon = "BarChart3",
                Order = 1,
                ParentMenuItemId = dashboardGroupId,
                Resource = "dashboard",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "analytics",
                NameEn = "Analytics",
                NameAr = "التحليلات",
                Href = "/analytics",
                Icon = "TrendingUp",
                Order = 2,
                ParentMenuItemId = dashboardGroupId,
                Resource = "analytics",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "audit",
                NameEn = "Audit Log",
                NameAr = "سجل التدقيق",
                Href = "/audit",
                Icon = "ScrollText",
                Order = 3,
                ParentMenuItemId = dashboardGroupId,
                Resource = "audit",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "security",
                NameEn = "Security Monitor",
                NameAr = "مراقب الأمان",
                Href = "/security",
                Icon = "ShieldCheck",
                Order = 4,
                ParentMenuItemId = dashboardGroupId,
                Resource = "security",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  2. IDENTITY & ACCESS
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = identityGroupId,
                Slug = "identity-group",
                NameEn = "Identity & Access",
                NameAr = "الهوية والوصول",
                Href = null,
                Icon = "UserCog",
                Order = 2,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "admins",
                NameEn = "Admins",
                NameAr = "المشرفون",
                Href = "/admins",
                Icon = "UserCog",
                Order = 1,
                ParentMenuItemId = identityGroupId,
                Resource = "admins",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "users",
                NameEn = "Users",
                NameAr = "المستخدمون",
                Href = "/users",
                Icon = "Users",
                Order = 2,
                ParentMenuItemId = identityGroupId,
                Resource = "users",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "roles",
                NameEn = "Roles",
                NameAr = "الأدوار",
                Href = "/roles",
                Icon = "Shield",
                Order = 3,
                ParentMenuItemId = identityGroupId,
                Resource = "roles",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "user-groups",
                NameEn = "User Groups",
                NameAr = "مجموعات المستخدمين",
                Href = "/user-groups",
                Icon = "Users2",
                Order = 4,
                ParentMenuItemId = identityGroupId,
                Resource = "user_groups",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "permissions",
                NameEn = "Permissions",
                NameAr = "الصلاحيات",
                Href = "/settings/permissions",
                Icon = "Key",
                Order = 5,
                ParentMenuItemId = identityGroupId,
                Resource = "permissions",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  3. TENANCY
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = tenancyGroupId,
                Slug = "tenancy-group",
                NameEn = "Tenancy",
                NameAr = "الإيجار",
                Href = null,
                Icon = "Building2",
                Order = 3,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "tenants",
                NameEn = "Tenants",
                NameAr = "المستأجرون",
                Href = "/tenants",
                Icon = "Building2",
                Order = 1,
                ParentMenuItemId = tenancyGroupId,
                Resource = "tenants",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "tenant-settings",
                NameEn = "Branding",
                NameAr = "العلامة التجارية",
                Href = "/customization/branding",
                Icon = "Building",
                Order = 2,
                ParentMenuItemId = tenancyGroupId,
                Resource = "tenant_settings",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  4. CUSTOMIZATION
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = customizationGroupId,
                Slug = "customization-group",
                NameEn = "Customization",
                NameAr = "التخصيص",
                Href = null,
                Icon = "Paintbrush",
                Order = 4,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "menus",
                NameEn = "Menus",
                NameAr = "القوائم",
                Href = "/customization/menus",
                Icon = "Menu",
                Order = 1,
                ParentMenuItemId = customizationGroupId,
                Resource = "menus",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "customizer-studio",
                NameEn = "Customizer Studio",
                NameAr = "استوديو التخصيص",
                Href = "/customizer",
                Icon = "Paintbrush",
                Order = 2,
                ParentMenuItemId = customizationGroupId,
                Resource = "tenant_settings",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "theme-management",
                NameEn = "Themes",
                NameAr = "السمات",
                Href = "/customization/themes",
                Icon = "Palette",
                Order = 3,
                ParentMenuItemId = customizationGroupId,
                Resource = "themes",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "theme-gallery",
                NameEn = "Theme Gallery",
                NameAr = "معرض السمات",
                Href = "/customization/gallery",
                Icon = "Store",
                Order = 4,
                ParentMenuItemId = customizationGroupId,
                Resource = "themes",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  5. ENTITLEMENTS & BILLING
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = entitlementsGroupId,
                Slug = "entitlements-group",
                NameEn = "Entitlements & Billing",
                NameAr = "الاستحقاقات والفواتير",
                Href = null,
                Icon = "Crown",
                Order = 5,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "editions",
                NameEn = "Editions",
                NameAr = "الإصدارات",
                Href = "/entitlements/editions",
                Icon = "Crown",
                Order = 1,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "editions",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "features",
                NameEn = "Features",
                NameAr = "الميزات",
                Href = "/entitlements/features",
                Icon = "ToggleRight",
                Order = 2,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "features",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "feature-overrides",
                NameEn = "Feature Overrides",
                NameAr = "تجاوزات الميزات",
                Href = "/entitlements/overrides",
                Icon = "Layers",
                Order = 3,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "features",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "subscriptions-overview",
                NameEn = "Subscriptions",
                NameAr = "الاشتراكات",
                Href = "/entitlements/subscriptions",
                Icon = "CreditCard",
                Order = 4,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "subscriptions",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "billing",
                NameEn = "Billing & Payments",
                NameAr = "الفواتير والدفع",
                Href = "/entitlements/billing",
                Icon = "Receipt",
                Order = 5,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "billing",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "invoices",
                NameEn = "Invoices",
                NameAr = "الفواتير",
                Href = "/entitlements/invoices",
                Icon = "FileText",
                Order = 6,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "invoices",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  6. MESSAGING & COMMUNICATION
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = messagingGroupId,
                Slug = "messaging-group",
                NameEn = "Messaging",
                NameAr = "الرسائل",
                Href = null,
                Icon = "Mail",
                Order = 6,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "email-composer",
                NameEn = "Email Composer",
                NameAr = "محرر البريد الإلكتروني",
                Href = "/messaging/email-composer",
                Icon = "Mail",
                Order = 1,
                ParentMenuItemId = messagingGroupId,
                Resource = "emails",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "notifications-page",
                NameEn = "Notification Sender",
                NameAr = "مُرسل الإشعارات",
                Href = "/messaging/notifications",
                Icon = "Bell",
                Order = 2,
                ParentMenuItemId = messagingGroupId,
                Resource = "notifications",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "message-templates",
                NameEn = "Message Templates",
                NameAr = "قوالب الرسائل",
                Href = "/messaging/templates",
                Icon = "FileText",
                Order = 3,
                ParentMenuItemId = messagingGroupId,
                Resource = "message-templates",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "webhooks",
                NameEn = "Webhooks",
                NameAr = "الويب هوك",
                Href = "/messaging/webhooks",
                Icon = "Webhook",
                Order = 4,
                ParentMenuItemId = messagingGroupId,
                Resource = "webhooks",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  7. COMPLIANCE & GOVERNANCE
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = complianceGroupId,
                Slug = "compliance-group",
                NameEn = "Compliance & Governance",
                NameAr = "الامتثال والحوكمة",
                Href = null,
                Icon = "Scale",
                Order = 7,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "retention-policies",
                NameEn = "Retention Policies",
                NameAr = "سياسات الاحتفاظ",
                Href = "/compliance/retention",
                Icon = "Clock",
                Order = 1,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "data-subject-requests",
                NameEn = "DSR Requests",
                NameAr = "طلبات أصحاب البيانات",
                Href = "/compliance/dsr",
                Icon = "UserCheck",
                Order = 2,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "consent-log",
                NameEn = "Consent Log",
                NameAr = "سجل الموافقة",
                Href = "/compliance/consent",
                Icon = "ClipboardCheck",
                Order = 3,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-evidence",
                NameEn = "Evidence Export",
                NameAr = "تصدير الأدلة",
                Href = "/compliance/evidence",
                Icon = "FileStack",
                Order = 4,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "security-policies",
                NameEn = "Security Policies",
                NameAr = "سياسات الأمان",
                Href = "/security/ip-policies",
                Icon = "ShieldAlert",
                Order = 5,
                ParentMenuItemId = complianceGroupId,
                Resource = "security",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  8. ECOSYSTEM
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = ecosystemGroupId,
                Slug = "ecosystem-group",
                NameEn = "Ecosystem",
                NameAr = "النظام البيئي",
                Href = null,
                Icon = "Boxes",
                Order = 8,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "plugins",
                NameEn = "Plugins",
                NameAr = "الإضافات",
                Href = "/plugins",
                Icon = "Plug",
                Order = 1,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "plugins",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "marketplace",
                NameEn = "Marketplace",
                NameAr = "السوق",
                Href = "/marketplace",
                Icon = "Store",
                Order = 2,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "plugins",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "integrations",
                NameEn = "Integrations",
                NameAr = "التكاملات",
                Href = "/integrations",
                Icon = "Link",
                Order = 3,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "integrations",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "templates",
                NameEn = "Templates",
                NameAr = "القوالب",
                Href = "/templates",
                Icon = "LayoutTemplate",
                Order = 4,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "templates",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "workflows",
                NameEn = "Workflows",
                NameAr = "مسارات العمل",
                Href = "/workflows",
                Icon = "GitBranch",
                Order = 5,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "workflows",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "reports",
                NameEn = "Reports",
                NameAr = "التقارير",
                Href = "/reports",
                Icon = "PieChart",
                Order = 6,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "reports",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "bulk-operations",
                NameEn = "Bulk Operations",
                NameAr = "العمليات المجمعة",
                Href = "/bulk-operations",
                Icon = "Database",
                Order = 7,
                ParentMenuItemId = ecosystemGroupId,
                Resource = "bulk_operations",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  9. SYSTEM & CONFIGURATION
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = systemGroupId,
                Slug = "system-group",
                NameEn = "System & Configuration",
                NameAr = "النظام والتكوين",
                Href = null,
                Icon = "Settings",
                Order = 9,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "identity-providers",
                NameEn = "Identity Providers",
                NameAr = "موفرو الهوية",
                Href = "/settings/identity-providers",
                Icon = "Fingerprint",
                Order = 1,
                ParentMenuItemId = systemGroupId,
                Resource = "identity_providers",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "oauth-apps",
                NameEn = "OAuth Apps",
                NameAr = "تطبيقات OAuth",
                Href = "/settings/oauth-apps",
                Icon = "KeyRound",
                Order = 2,
                ParentMenuItemId = systemGroupId,
                Resource = "oauth_apps",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "developer-portal",
                NameEn = "Developer Portal",
                NameAr = "بوابة المطورين",
                Href = "/developer",
                Icon = "Code",
                Order = 7,
                ParentMenuItemId = systemGroupId,
                Resource = "developer",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "graphql-explorer",
                NameEn = "GraphQL Explorer",
                NameAr = "مستكشف GraphQL",
                Href = "/graphql",
                Icon = "Code",
                Order = 8,
                ParentMenuItemId = systemGroupId,
                Resource = "admins",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "recycle-bin",
                NameEn = "Recycle Bin",
                NameAr = "سلة المحذوفات",
                Href = "/recycle-bin",
                Icon = "Trash2",
                Order = 9,
                ParentMenuItemId = systemGroupId,
                Resource = "recycle_bin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
        };

        await context.MenuItems.AddRangeAsync(menuItems, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Menu items seeded successfully ({Count} items).", menuItems.Count);
    }
}
