

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Global payment gateway configuration.
/// Controls which gateways are enabled and the default gateway.
/// </summary>
public class PaymentGatewaySettings
{
    public const string SectionName = "PaymentGateways";

    /// <summary>Default payment gateway for new subscriptions (Paymob for MENA-first, Stripe, PayPal).</summary>
    public string DefaultGateway { get; set; } = "Paymob";

    /// <summary>Whether PayPal gateway is enabled.</summary>
    public bool PayPalEnabled { get; set; } = false;

    /// <summary>Whether Paymob gateway is enabled (MENA region).</summary>
    public bool PaymobEnabled { get; set; } = true;

    /// <summary>Whether tenants can override the default gateway.</summary>
    public bool AllowTenantOverride { get; set; } = true;
}
