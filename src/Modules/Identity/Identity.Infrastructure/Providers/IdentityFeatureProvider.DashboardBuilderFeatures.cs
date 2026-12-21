using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Admin override and shared admin/tenant pool feature and quota declarations.
/// Retired Dashboard Builder feature flags were removed under SCRIPE-834;
/// <c>Identity.DashboardBuilder.AdminOverride.Enabled</c> is retained solely while
/// <c>AdminSettingsOverridePolicyHelper</c> and <c>Admin.AdminSettingsJson</c> remain live.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetDashboardBuilderFeatures() =>
        [
            // ── Admin Override Gate (retained until AdminSettingsJson column drop PR-2) ──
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
