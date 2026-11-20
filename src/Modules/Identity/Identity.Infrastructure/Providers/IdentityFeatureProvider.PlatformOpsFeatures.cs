using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Audit retention, monitoring, analytics, reporting, and system settings feature declarations.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetPlatformOpsFeatures() =>
        [
            // ── Audit ──
            new(
                "Identity.Audit.Enabled",
                "Audit Logs",
                "سجلات التدقيق",
                "Enable audit logging sub-module",
                null,
                "Boolean",
                "false",
                "Modules",
                160
            ),
            new(
                "Identity.Audit.RetentionDays",
                "Audit Retention (days)",
                "مدة الاحتفاظ بسجلات التدقيق",
                "Days to retain audit logs before cleanup",
                null,
                "Numeric",
                "0",
                "Configuration",
                161
            ),
            new(
                "Identity.Audit.Export.Enabled",
                "Audit Export",
                "تصدير سجلات التدقيق",
                "Allow exporting audit logs as CSV/Excel/PDF",
                null,
                "Boolean",
                "false",
                "Modules",
                162
            ),
            // ── Recycle Bin ──
            new(
                "Identity.RecycleBin.Enabled",
                "Recycle Bin",
                "سلة المحذوفات",
                "Enable recycle bin for soft-deleted entities",
                null,
                "Boolean",
                "false",
                "Modules",
                170
            ),
            // ── Notifications ──
            new(
                "Identity.Notifications.Enabled",
                "Notifications",
                "الإشعارات",
                "Enable in-app notification system",
                null,
                "Boolean",
                "false",
                "Modules",
                182
            ),
            new(
                "Identity.Notifications.MaxPerDay",
                "Max Notifications/Day",
                "الحد الأقصى للإشعارات يومياً",
                "Maximum notifications per day per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                183
            ),
            // ── Menu & Dashboard ──
            new(
                "Identity.MenuCustomization.Enabled",
                "Menu Customization",
                "تخصيص القوائم",
                "Allow customizing navigation menu items",
                null,
                "Boolean",
                "false",
                "Modules",
                185
            ),
            new(
                "Identity.Dashboard.Enabled",
                "Dashboard",
                "لوحة المعلومات",
                "Enable dashboard with statistics and analytics",
                null,
                "Boolean",
                "false",
                "Modules",
                190
            ),
            new(
                "Identity.Dashboard.ExportReports.Enabled",
                "Export Reports",
                "تصدير التقارير",
                "Allow exporting dashboard reports as PDF/Excel",
                null,
                "Boolean",
                "false",
                "Modules",
                191
            ),
            // ── Theme Marketplace ──
            new(
                "Identity.ThemeMarketplace.Enabled",
                "Theme Marketplace",
                "سوق السمات",
                "Enable theme marketplace and theme bundle management",
                null,
                "Boolean",
                "false",
                "Modules",
                195
            ),
        ];
}
