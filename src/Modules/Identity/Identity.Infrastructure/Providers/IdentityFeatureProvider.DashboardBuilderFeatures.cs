using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// User override and shared user/tenant pool feature and quota declarations.
/// Retired Dashboard Builder feature flags were removed under SCRIPE-834;
/// <c>Identity.DashboardBuilder.UserOverride.Enabled</c> is retained solely while
/// <c>UserSettingsOverridePolicyHelper</c> and <c>User.UserSettingsJson</c> remain live.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetDashboardBuilderFeatures() =>
        [
            // ── User Override Gate (retained until UserSettingsJson column drop PR-2) ──
            new(
                "Identity.DashboardBuilder.UserOverride.Enabled",
                "User Override Control",
                "تحكم تجاوز المشرف",
                "Allow tenants to toggle AllowUserThemeOverride for per-user customization",
                null,
                "Boolean",
                "false",
                "Security",
                202
            ),
            // ── User Pool (shared across Identity + Tenancy) ──
            new(
                "Identity.UserPoolMode",
                "User Pool Mode",
                "وضع تجمع المسؤولين",
                "User quota allocation mode: shared, separate, or per_child",
                null,
                "String",
                "per_child",
                "Configuration",
                211
            ),
            new(
                "Identity.TotalUserPool",
                "Total User Pool",
                "إجمالي تجمع المسؤولين",
                "Total user pool shared across the tenant hierarchy tree (-1 = unlimited)",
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
