using Core.Application.Abstractions.Seeding;

namespace Integrations.Infrastructure.Providers;

/// <summary>
/// Integrations module feature provider.
/// </summary>
public sealed class IntegrationsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Integrations";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Integrations.Access",
                "Integrations Module Access",
                "الوصول لوحدة التكاملات",
                "Enable Integrations module access for tenant",
                null,
                "Boolean",
                "false",
                "Modules",
                700
            ),
            new(
                "Integrations.Enabled",
                "Integrations Module Enabled",
                "تفعيل وحدة التكاملات",
                "Enable all Integrations functions",
                null,
                "Boolean",
                "false",
                "Modules",
                701
            ),
            new(
                "Integrations.Webhooks.Enabled",
                "Webhooks",
                "خطافات الويب",
                "Enable webhook subscription management",
                null,
                "Boolean",
                "false",
                "Modules",
                710
            ),
            new(
                "Integrations.Webhooks.MaxPerTenant",
                "Max Webhooks",
                "الحد الأقصى للخطافات",
                "Maximum webhook subscriptions per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                711
            ),
            new(
                "Integrations.ApiKeys.Enabled",
                "API Keys",
                "مفاتيح واجهة برمجة التطبيقات",
                "Enable API key management for system integration",
                null,
                "Boolean",
                "false",
                "Modules",
                712
            ),
            new(
                "Integrations.ApiKeys.MaxPerTenant",
                "Max API Keys",
                "الحد الأقصى لمفاتيح API",
                "Maximum active API keys per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                713
            ),
        ];
}
