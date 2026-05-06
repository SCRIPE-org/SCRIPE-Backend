using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Menu item seeder.
///
/// NEW (provider-based): SyncFromProvidersAsync collects all IModuleMenuProvider
/// registrations and smart-syncs (upsert by Slug) menu items into the database.
/// WorkspaceId is resolved via the Workspace.Key foreign key.
///
/// Strategy:
///   • Slug is the natural sync key — stable, globally unique, never change once deployed.
///   • New slugs → INSERT (IsSystem = true)
///   • Existing system items (IsSystem = true) → UPDATE metadata only (name, icon, order, href)
///   • Custom items (IsSystem = false) → NEVER modified by this seeder
///   • Hierarchy: Children are inserted with ParentMenuItemId set to the parent's DB Id.
///   • WorkspaceId: resolved from Workspace.Key after WorkspaceSeeder has run.
///
/// LEGACY FALLBACK: SeedIfEmptyAsync is kept for backward-compatibility.
/// It seeds the old flat structure only when the table is completely empty.
/// </summary>
public static class MenuItemSeeder
{
    /// <summary>
    /// NEW: Provider-aware smart-sync. Run AFTER WorkspaceSeeder so Workspaces exist.
    /// </summary>
    public static async Task SyncFromProvidersAsync(
        IdentityDbContext context,
        IEnumerable<IModuleMenuProvider> providers,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Build a workspace key → DB Id map for FK resolution
        var workspacesByKey = await context.Workspaces
            .AsNoTracking()
            .Where(w => !w.IsDeleted)
            .ToDictionaryAsync(w => w.Key.ToLowerInvariant(), w => w.Id, ct);

        // Build slug → existing MenuItem map (incl. soft-deleted for upsert safety)
        var existingBySlug = await context.MenuItems
            .IgnoreQueryFilters()
            .ToDictionaryAsync(m => m.Slug.ToLowerInvariant(), ct);

        var counter = new SyncCounter();

        foreach (var provider in providers)
        {
            // Resolve the workspace for this provider
            workspacesByKey.TryGetValue(
                provider.Workspace.Key.ToLowerInvariant(),
                out var workspaceId
            );

            // Flatten the tree (DFS) and sync each item
            await SyncItemsAsync(
                context,
                provider.GetMenuItems(),
                parentId: null,
                workspaceId: workspaceId == Guid.Empty ? null : workspaceId,
                existingBySlug,
                counter,
                ct
            );
        }

        if (counter.Inserted > 0 || counter.Updated > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Menu sync complete: {Inserted} inserted, {Updated} updated",
                counter.Inserted,
                counter.Updated
            );
        }
        else
        {
            logger.LogDebug("Menu sync: all items up-to-date");
        }
    }

    // ── Counter class (ref ints not allowed in async methods in C#) ──
    private sealed class SyncCounter
    {
        public int Inserted;
        public int Updated;
    }

    // ── Recursive tree sync ─────────────────────────────────────
    private static async Task SyncItemsAsync(
        IdentityDbContext context,
        IReadOnlyList<MenuItemDefinition> items,
        Guid? parentId,
        Guid? workspaceId,
        Dictionary<string, MenuItem> existingBySlug,
        SyncCounter counter,
        CancellationToken ct
    )
    {
        foreach (var def in items)
        {
            Guid itemId;

            if (existingBySlug.TryGetValue(def.Slug.ToLowerInvariant(), out var existing))
            {
                // Only update system-managed items (preserve admin customizations)
                if (existing.IsSystem)
                {
                    var changed = false;

                    if (existing.NameEn != def.NameEn) { existing.NameEn = def.NameEn; changed = true; }
                    if (existing.NameAr != def.NameAr) { existing.NameAr = def.NameAr; changed = true; }
                    if (existing.Icon != def.Icon) { existing.Icon = def.Icon; changed = true; }
                    if (existing.Order != def.SortOrder) { existing.Order = def.SortOrder; changed = true; }
                    if (existing.Href != def.Route) { existing.Href = def.Route; changed = true; }
                    if (existing.Resource != def.Resource) { existing.Resource = def.Resource; changed = true; }
                    if (existing.RequiresTenantContext != def.RequiresTenantContext)
                    {
                        existing.RequiresTenantContext = def.RequiresTenantContext;
                        changed = true;
                    }
                    // Assign workspace if not already set (migration path)
                    if (workspaceId.HasValue && existing.WorkspaceId != workspaceId)
                    {
                        existing.WorkspaceId = workspaceId;
                        changed = true;
                    }
                    // Restore if soft-deleted
                    if (existing.IsDeleted)
                    {
                        existing.IsDeleted = false;
                        existing.DeletedAt = null;
                        changed = true;
                    }

                    if (changed)
                        counter.Updated++;
                }
                itemId = existing.Id;
            }
            else
            {
                // Insert new item
                var newItem = new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = def.Slug,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    Icon = def.Icon,
                    Href = def.Route,
                    Order = def.SortOrder,
                    Resource = def.Resource,
                    ParentMenuItemId = parentId,
                    WorkspaceId = workspaceId,
                    RequiresTenantContext = def.RequiresTenantContext,
                    IsActive = true,
                    IsSystem = true,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.MenuItems.AddAsync(newItem, ct);
                existingBySlug[def.Slug.ToLowerInvariant()] = newItem;
                itemId = newItem.Id;
                counter.Inserted++;
            }

            // Recurse into children
            if (def.Children is { Count: > 0 })
            {
                await SyncItemsAsync(
                    context, def.Children,
                    parentId: itemId,
                    workspaceId: workspaceId,
                    existingBySlug,
                    counter, ct
                );
            }
        }
    }

    // ────────────────────────────────────────────────────────────
    //  LEGACY: Seed-once strategy (table must be empty).
    //  Kept for backward compatibility during migration.
    // ────────────────────────────────────────────────────────────
    public static async Task SeedIfEmptyAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.MenuItems.AnyAsync(ct))
            return;

        logger.LogInformation("Seeding menu items...");

        // ── Parent group IDs ──
        var dashboardGroupId = Guid.NewGuid();
        var mainGroupId = Guid.NewGuid();
        var entitlementsGroupId = Guid.NewGuid();
        var paymentsGroupId = Guid.NewGuid();
        var messagingGroupId = Guid.NewGuid();
        var complianceGroupId = Guid.NewGuid();
        var systemGroupId = Guid.NewGuid();
        var myAccountGroupId = Guid.NewGuid();

        var menuItems = new List<MenuItem>
        {
            // ═══════════════════════════════════════════════════
            //  1. DASHBOARD GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = dashboardGroupId,
                Slug = "dashboard-group",
                NameEn = "Dashboard",
                NameAr = "لوحة التحكم",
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
                NameEn = "Security",
                NameAr = "الأمان",
                Href = "/security",
                Icon = "ShieldCheck",
                Order = 4,
                ParentMenuItemId = dashboardGroupId,
                Resource = "security",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  2. MANAGEMENT GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = mainGroupId,
                Slug = "main-group",
                NameEn = "Management",
                NameAr = "الإدارة",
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
                ParentMenuItemId = mainGroupId,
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
                ParentMenuItemId = mainGroupId,
                Resource = "users",
                IsActive = true,
                RequiresTenantContext = true,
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
                ParentMenuItemId = mainGroupId,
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
                Icon = "Users",
                Order = 4,
                ParentMenuItemId = mainGroupId,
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
                ParentMenuItemId = mainGroupId,
                Resource = "permissions",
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
                Order = 6,
                ParentMenuItemId = mainGroupId,
                Resource = "tenants",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  3. ENTITLEMENTS GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = entitlementsGroupId,
                Slug = "entitlements-group",
                NameEn = "Entitlements",
                NameAr = "الاستحقاقات",
                Href = null,
                Icon = "Crown",
                Order = 3,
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
                RequiresPlatformContext = true,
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
                RequiresPlatformContext = true,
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
                Order = 3,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "subscriptions",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "invoices",
                NameEn = "Invoices",
                NameAr = "الفواتير",
                Href = "/entitlements/invoices",
                Icon = "Receipt",
                Order = 4,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "invoices",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "billing-dashboard",
                NameEn = "Revenue Dashboard",
                NameAr = "لوحة الإيرادات",
                Href = "/entitlements/billing-dashboard",
                Icon = "DollarSign",
                Order = 5,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "billing",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "revenue-analytics",
                NameEn = "Revenue Analytics",
                NameAr = "تحليلات الإيرادات",
                Href = "/entitlements/analytics",
                Icon = "LineChart",
                Order = 6,
                ParentMenuItemId = entitlementsGroupId,
                Resource = "revenue_analytics",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  4. PAYMENTS GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = paymentsGroupId,
                Slug = "payments-group",
                NameEn = "Payments",
                NameAr = "عمليات الدفع",
                Href = null,
                Icon = "CreditCard",
                Order = 4,
                Resource = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "payment-gateways",
                NameEn = "Payment Gateways",
                NameAr = "بوابات الدفع",
                Href = "/payment-gateways",
                Icon = "CreditCard",
                Order = 1,
                ParentMenuItemId = paymentsGroupId,
                Resource = "payment_gateways",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "stripe-connect",
                NameEn = "Stripe Connect",
                NameAr = "Stripe Connect",
                Href = "/entitlements/stripe-connect",
                Icon = "CreditCard",
                Order = 2,
                ParentMenuItemId = paymentsGroupId,
                Resource = "stripe_connect",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "platform-stripe",
                NameEn = "Stripe Account",
                NameAr = "حساب Stripe",
                Href = "/entitlements/platform-stripe",
                Icon = "Wallet",
                Order = 3,
                ParentMenuItemId = paymentsGroupId,
                Resource = "platform_stripe",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "commissions-dashboard",
                NameEn = "Commissions",
                NameAr = "العمولات",
                Href = "/entitlements/commissions",
                Icon = "BarChart3",
                Order = 4,
                ParentMenuItemId = paymentsGroupId,
                Resource = "commissions",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "commission-ledger",
                NameEn = "Commission Ledger",
                NameAr = "سجل العمولات",
                Href = "/entitlements/commission-ledger",
                Icon = "ScrollText",
                Order = 5,
                ParentMenuItemId = paymentsGroupId,
                Resource = "commissions",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "commission-invoices",
                NameEn = "Commission Invoices",
                NameAr = "فواتير العمولات",
                Href = "/entitlements/commission-invoices",
                Icon = "Receipt",
                Order = 6,
                ParentMenuItemId = paymentsGroupId,
                Resource = "commissions",
                IsActive = true,
                RequiresPlatformContext = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  5. MESSAGING GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = messagingGroupId,
                Slug = "messaging-group",
                NameEn = "Messaging",
                NameAr = "الرسائل",
                Href = null,
                Icon = "Mail",
                Order = 5,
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
            //  6. COMPLIANCE & GOVERNANCE GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = complianceGroupId,
                Slug = "compliance-group",
                NameEn = "Compliance & Governance",
                NameAr = "الامتثال والحوكمة",
                Href = null,
                Icon = "Scale",
                Order = 6,
                Resource = null,
                FeatureFlag = "Compliance.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-dashboard",
                NameEn = "Compliance Dashboard",
                NameAr = "لوحة الامتثال",
                Href = "/compliance",
                Icon = "ClipboardCheck",
                Order = 1,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_dashboard",
                FeatureFlag = "Compliance.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-dsr",
                NameEn = "Data Subject Requests",
                NameAr = "طلبات أصحاب البيانات",
                Href = "/compliance/dsr",
                Icon = "ShieldAlert",
                Order = 2,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_dsr",
                FeatureFlag = "Compliance.Dsr.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-consent",
                NameEn = "Consent Management",
                NameAr = "إدارة الموافقة",
                Href = "/compliance/consent",
                Icon = "FileStack",
                Order = 3,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_consent",
                FeatureFlag = "Compliance.ConsentManagement.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-retention",
                NameEn = "Retention Policies",
                NameAr = "سياسات الاحتفاظ بالبيانات",
                Href = "/compliance/retention",
                Icon = "Clock",
                Order = 4,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_retention",
                FeatureFlag = "Compliance.Retention.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-inventory",
                NameEn = "Data Inventory",
                NameAr = "مخزون البيانات",
                Href = "/compliance/inventory",
                Icon = "Database",
                Order = 5,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_data_inventory",
                FeatureFlag = "Compliance.DataInventory.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-regulations",
                NameEn = "Regulations",
                NameAr = "اللوائح والأطر",
                Href = "/compliance/regulations",
                Icon = "BookOpen",
                Order = 6,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_regulations",
                FeatureFlag = "Compliance.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "compliance-reports",
                NameEn = "Compliance Reports",
                NameAr = "تقارير الامتثال",
                Href = "/compliance/reports",
                Icon = "FileText",
                Order = 7,
                ParentMenuItemId = complianceGroupId,
                Resource = "compliance_reports",
                FeatureFlag = "Compliance.Reports.Enabled",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },


            // ═══════════════════════════════════════════════════
            //  7. SYSTEM SETTINGS GROUP
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = systemGroupId,
                Slug = "system-group",
                NameEn = "System Settings",
                NameAr = "إعدادات النظام",
                Href = null,
                Icon = "Settings",
                Order = 7,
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
                ParentMenuItemId = systemGroupId,
                Resource = "menus",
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
                Order = 2,
                ParentMenuItemId = systemGroupId,
                Resource = "recycle_bin",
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
                Order = 3,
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
                Order = 4,
                ParentMenuItemId = systemGroupId,
                Resource = "oauth_apps",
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
                Order = 5,
                ParentMenuItemId = systemGroupId,
                Resource = "tenant_settings",
                IsActive = true,
                RequiresTenantContext = true,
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
                Order = 6,
                ParentMenuItemId = systemGroupId,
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
                Order = 7,
                ParentMenuItemId = systemGroupId,
                Resource = "themes",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            },

            // ═══════════════════════════════════════════════════
            //  7. MY ACCOUNT GROUP (Tenant Self-Service)
            // ═══════════════════════════════════════════════════
            new()
            {
                Id = myAccountGroupId,
                Slug = "my-account-group",
                NameEn = "My Account",
                NameAr = "حسابي",
                Href = null,
                Icon = "Wallet",
                Order = 8,
                Resource = null,
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "my-subscription",
                NameEn = "My Subscription",
                NameAr = "اشتراكي",
                Href = "/my-subscription",
                Icon = "CreditCard",
                Order = 1,
                ParentMenuItemId = myAccountGroupId,
                Resource = null,
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "my-stripe-account",
                NameEn = "My Payment Account",
                NameAr = "حساب الدفع الخاص بي",
                Href = "/my-stripe-account",
                Icon = "Landmark",
                Order = 2,
                ParentMenuItemId = myAccountGroupId,
                Resource = "tenant_stripe_connect",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "my-payment-methods",
                NameEn = "Payment Methods",
                NameAr = "طرق الدفع",
                Href = "/my-payment-methods",
                Icon = "Wallet",
                Order = 3,
                ParentMenuItemId = myAccountGroupId,
                Resource = "tenant_payment_gateways",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "tenant-plans",
                NameEn = "Tenant Plans",
                NameAr = "خطط المستأجر",
                Href = "/entitlements/tenant-plans",
                Icon = "LayoutList",
                Order = 4,
                ParentMenuItemId = myAccountGroupId,
                Resource = "tenant_plans",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "user-subscriptions",
                NameEn = "User Subscriptions",
                NameAr = "اشتراكات المستخدمين",
                Href = "/entitlements/user-subscriptions",
                Icon = "UserCheck",
                Order = 5,
                ParentMenuItemId = myAccountGroupId,
                Resource = "user_subscriptions",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "tenant-feature-definitions",
                NameEn = "Feature Definitions",
                NameAr = "تعريفات الميزات",
                Href = "/entitlements/tenant-feature-definitions",
                Icon = "ToggleRight",
                Order = 6,
                ParentMenuItemId = myAccountGroupId,
                Resource = "tenant_feature_definitions",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "payouts",
                NameEn = "Payouts",
                NameAr = "المدفوعات",
                Href = "/entitlements/payouts",
                Icon = "Landmark",
                Order = 7,
                ParentMenuItemId = myAccountGroupId,
                Resource = "billing",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Slug = "tenant-settings",
                NameEn = "Tenant Settings",
                NameAr = "إعدادات المستأجر",
                Href = "/customization/branding",
                Icon = "Building",
                Order = 8,
                ParentMenuItemId = myAccountGroupId,
                Resource = "tenant_settings",
                IsActive = true,
                RequiresTenantContext = true,
                CreatedAt = DateTime.UtcNow,
            }
        };

        await context.MenuItems.AddRangeAsync(menuItems, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Menu items seeded successfully ({Count} items).", menuItems.Count);
    }
}
