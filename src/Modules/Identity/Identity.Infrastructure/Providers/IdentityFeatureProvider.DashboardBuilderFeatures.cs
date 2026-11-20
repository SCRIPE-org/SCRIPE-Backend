using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Login theme customization and dashboard builder feature and quota declarations.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetDashboardBuilderFeatures() =>
        [
            // ── Dashboard Builder ──
            new(
                "Identity.DashboardBuilder.Enabled",
                "Dashboard Builder",
                "منشئ لوحة المعلومات",
                "Enable full dashboard builder in Customizer Studio",
                null,
                "Boolean",
                "false",
                "Modules",
                196
            ),
            new(
                "Identity.DashboardBuilder.MaxLayouts",
                "Max Dashboard Layouts",
                "الحد الأقصى لتخطيطات لوحة المعلومات",
                "Number of layout templates accessible (-1 = all, 0 = none)",
                null,
                "Numeric",
                "8",
                "Quotas",
                197
            ),
            new(
                "Identity.DashboardBuilder.CustomColors.Enabled",
                "Custom Colors",
                "ألوان مخصصة",
                "Allow custom hex color pickers for primary, secondary, and background colors",
                null,
                "Boolean",
                "false",
                "Modules",
                198
            ),
            new(
                "Identity.DashboardBuilder.Gradients.Enabled",
                "Gradient Backgrounds",
                "خلفيات متدرجة",
                "Allow gradient background mode with direction and theme selection",
                null,
                "Boolean",
                "false",
                "Modules",
                199
            ),
            new(
                "Identity.DashboardBuilder.ComponentStyles.Enabled",
                "Component Styles",
                "أنماط المكونات",
                "Allow component style customization (tables, buttons, inputs, badges, modals)",
                null,
                "Boolean",
                "false",
                "Modules",
                200
            ),
            new(
                "Identity.DashboardBuilder.HoverEffects.Enabled",
                "Hover Effects",
                "تأثيرات التمرير",
                "Allow hover effect type and intensity configuration",
                null,
                "Boolean",
                "false",
                "Modules",
                201
            ),
            new(
                "Identity.DashboardBuilder.AdminOverride.Enabled",
                "Admin Override Control",
                "تحكم تجاوز المشرف",
                "Allow tenants to toggle AllowAdminThemeOverride for per-admin customization",
                null,
                "Boolean",
                "false",
                "Security",
                202
            ),
            new(
                "Identity.DashboardBuilder.AdminOverride.PathControl",
                "Admin Override Paths",
                "مسارات تجاوز المشرف",
                "Allow fine-grained path-based whitelist for admin setting overrides",
                null,
                "Boolean",
                "false",
                "Security",
                203
            ),
            new(
                "Identity.DashboardBuilder.Presets.Enabled",
                "Dashboard Presets",
                "قوالب لوحة المعلومات",
                "Access to dashboard preset gallery with 20+ curated presets",
                null,
                "Boolean",
                "false",
                "Modules",
                204
            ),
            new(
                "Identity.DashboardBuilder.Presets.MaxSaved",
                "Max Saved Presets",
                "الحد الأقصى للقوالب المحفوظة",
                "Max custom presets a tenant can save (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                205
            ),
            new(
                "Identity.DashboardBuilder.ExportImport.Enabled",
                "Export/Import Config",
                "تصدير/استيراد الإعدادات",
                "Allow JSON export/import of dashboard configuration",
                null,
                "Boolean",
                "false",
                "Modules",
                206
            ),
            new(
                "Identity.DashboardBuilder.LogoCustomization.Enabled",
                "Logo Customization",
                "تخصيص الشعار",
                "Allow logo type, animation, and size customization",
                null,
                "Boolean",
                "false",
                "Modules",
                207
            ),
            // ── Admin Pool (shared across Identity + Tenancy) ──
            new(
                "Identity.AdminPoolMode",
                "Admin Pool Mode",
                "وضع تجمع المسؤولين",
                "Admin quota allocation mode: shared, separate, or per_child",
                null,
                "String",
                "per_child",
                "Configuration",
                211
            ),
            new(
                "Identity.TotalAdminPool",
                "Total Admin Pool",
                "إجمالي تجمع المسؤولين",
                "Total admin pool shared across the tenant hierarchy tree (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Quotas",
                306
            ),
            new(
                "Identity.TotalTenantPool",
                "Total Tenant Pool",
                "إجمالي تجمع المستأجرين",
                "Total tenant pool shared across the tenant hierarchy tree (-1 = unlimited)",
                null,
                "Numeric",
                "0",
                "Quotas",
                307
            ),
        ];
}
