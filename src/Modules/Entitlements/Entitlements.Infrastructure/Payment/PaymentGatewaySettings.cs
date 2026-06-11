

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Global payment gateway configuration.
/// Controls which gateways are enabled and the default gateway.
/// </summary>
public class PaymentGatewaySettings
{
    public const string SectionName = "PaymentGateways";

    /// <summary>Default payment gateway for new subscriptions (Stripe, PayPal, Paymob).</summary>
    public string DefaultGateway { get; set; } = "Stripe";

    /// <summary>Whether PayPal gateway is enabled.</summary>
    public bool PayPalEnabled { get; set; } = false;

    /// <summary>Whether Paymob gateway is enabled (MENA region).</summary>
    public bool PaymobEnabled { get; set; } = false;

    /// <summary>Whether tenants can override the default gateway.</summary>
    public bool AllowTenantOverride { get; set; } = true;
}
