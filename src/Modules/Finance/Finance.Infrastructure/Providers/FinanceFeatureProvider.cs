using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;

namespace Finance.Infrastructure.Providers;

/// <summary>
/// Sovereign feature definition provider for the Finance module.
/// Automatically collected by FeatureSeeder on application startup.
/// </summary>
public sealed class FinanceFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Finance";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "Finance.Enabled",
                "Finance Operations",
                "العمليات المالية",
                "Master license enabling invoicing, customer receivables, and recorded payment tracking.",
                "الترخيص الأساسي لتشغيل الفواتير ومستحقات العملاء وتسجيل المدفوعات.",
                "Boolean",
                "false",
                "Finance Operations",
                10
            ),
            new(
                "Finance.OnlineGateways.Enabled",
                "Online Payment Gateways",
                "بوابات الدفع الإلكتروني",
                "Enables digital payment gateway capture, webhooks, and automatic receipt reconciliation.",
                "تفعيل التحصيل عبر بوابات الدفع الإلكتروني والمطابقة التلقائية للإيصالات.",
                "Boolean",
                "false",
                "Finance Operations",
                20
            ),
        ];
}
