using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Feature catalog on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
///
/// Features are defined by the platform and represent controllable
/// capabilities/quotas that editions can configure.
///
/// Name = stable system key (e.g. "Identity.MaxAdminsPerTenant").
/// DisplayNameEn/Ar = user-facing labels for the UI.
/// </summary>
public static class FeatureSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("FeatureSeeder");
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

        var features = GetFeatureDefinitions();
        var created = 0;

        foreach (var def in features)
        {
            var existing = await repo.GetByNameAsync(def.Name);
            if (existing != null)
                continue;

            await repo.AddAsync(
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = def.Name,
                    DisplayNameEn = def.DisplayNameEn,
                    DisplayNameAr = def.DisplayNameAr,
                    ValueType = def.ValueType,
                    DefaultValue = def.DefaultValue,
                    Module = def.Module,
                    Description = def.Description,
                    Category = def.Category,
                    SortOrder = def.SortOrder,
                    IsVisibleInUI = def.IsVisibleInUI,
                    IsSystem = true,
                    IsActive = true,
                }
            );

            created++;
        }

        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("FeatureSeeder: Created {Count} new features", created);
        }
    }

    private static List<FeatureDef> GetFeatureDefinitions() =>
        [
            // ═══════════════════════════════════════════════════════════
            // ── Identity Module ──
            // ═══════════════════════════════════════════════════════════
            F(
                "Identity.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Identity module access",
                "Identity Module",
                "وحدة الهوية",
                "Modules",
                10
            ),
            F(
                "Identity.MaxAdminsPerTenant",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum admins per tenant (-1 = unlimited)",
                "Max Admins Per Tenant",
                "الحد الأقصى للمشرفين لكل مستأجر",
                "Quotas",
                20
            ),
            F(
                "Identity.MaxRolesPerTenant",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum roles per tenant (-1 = unlimited)",
                "Max Roles Per Tenant",
                "الحد الأقصى للأدوار لكل مستأجر",
                "Quotas",
                30
            ),
            F(
                "Identity.MaxDirectChildren",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum direct child tenants (-1 = unlimited)",
                "Max Direct Children",
                "الحد الأقصى للمستأجرين الفرعيين",
                "Quotas",
                40
            ),
            F(
                "Identity.Require2FA",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Force two-factor authentication",
                "Require 2FA",
                "تفعيل المصادقة الثنائية",
                "Security",
                50
            ),
            F(
                "Identity.AuditRetentionDays",
                FeatureValueType.Numeric,
                "90",
                "Identity",
                "Days to retain audit logs",
                "Audit Retention Days",
                "مدة الاحتفاظ بسجلات التدقيق",
                "Configuration",
                60
            ),
            F(
                "Identity.UserGroups",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "User groups feature",
                "User Groups",
                "مجموعات المستخدمين",
                "Modules",
                70
            ),
            // ── Identity Granular Toggles (dual-gate: set via Bundles) ──
            F(
                "Identity.Impersonation.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Admin impersonation capability",
                "Impersonation",
                "انتحال الصفة",
                "Security",
                80
            ),
            F(
                "Identity.DrillDown.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Tenant drill-down capability",
                "Drill-Down",
                "التصفح العميق للمستأجرين",
                "Security",
                90
            ),
            F(
                "Identity.BulkOperations.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Bulk admin operations (activate/deactivate/delete)",
                "Bulk Operations",
                "العمليات بالجملة",
                "Modules",
                100
            ),
            F(
                "Identity.CascadeDelete.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Cascade tenant deletion",
                "Cascade Delete",
                "الحذف المتسلسل",
                "Security",
                110
            ),
            // ═══════════════════════════════════════════════════════════
            // ── Communication Module ──
            // ═══════════════════════════════════════════════════════════
            F(
                "Communication.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Communication module access",
                "Communication Module",
                "وحدة الاتصالات",
                "Modules",
                200
            ),
            F(
                "Communication.EmailTemplates",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Custom email templates",
                "Email Templates",
                "قوالب البريد الإلكتروني",
                "Modules",
                210
            ),
            F(
                "Communication.Webhooks",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Webhook subscriptions",
                "Webhooks",
                "خطافات الويب",
                "Modules",
                220
            ),
            // ═══════════════════════════════════════════════════════════
            // ── Media Module ──
            // ═══════════════════════════════════════════════════════════
            F(
                "Media.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Media",
                "Media/file upload module access",
                "Media Module",
                "وحدة الوسائط",
                "Modules",
                300
            ),
            F(
                "Media.MaxStorageMB",
                FeatureValueType.Numeric,
                "1024",
                "Media",
                "Maximum storage per tenant in MB (-1 = unlimited)",
                "Max Storage (MB)",
                "الحد الأقصى للتخزين (ميجا)",
                "Quotas",
                310
            ),
            // ═══════════════════════════════════════════════════════════
            // ── Tenancy Module ──
            // ═══════════════════════════════════════════════════════════
            F(
                "Tenancy.MaxDepth",
                FeatureValueType.Numeric,
                "3",
                "Tenancy",
                "Maximum tenant hierarchy depth",
                "Max Hierarchy Depth",
                "أقصى عمق للتسلسل الهرمي",
                "Quotas",
                400
            ),
            F(
                "Tenancy.RetailerEditions",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenant to create retail editions",
                "Retailer Editions",
                "إصدارات الموزعين",
                "Modules",
                410
            ),
        ];

    private static FeatureDef F(
        string name,
        FeatureValueType type,
        string defaultVal,
        string module,
        string desc,
        string displayNameEn,
        string displayNameAr,
        string category,
        int sortOrder,
        bool isVisibleInUI = true
    ) =>
        new(
            name,
            type,
            defaultVal,
            module,
            desc,
            displayNameEn,
            displayNameAr,
            category,
            sortOrder,
            isVisibleInUI
        );

    private sealed record FeatureDef(
        string Name,
        FeatureValueType ValueType,
        string DefaultValue,
        string Module,
        string Description,
        string DisplayNameEn,
        string DisplayNameAr,
        string Category,
        int SortOrder,
        bool IsVisibleInUI
    );
}
