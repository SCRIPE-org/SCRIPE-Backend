namespace Entitlements.Domain.Entities;

/// <summary>Supported payment gateway providers.</summary>
public enum PaymentGatewayType
{
    /// <summary>Stripe payment gateway.</summary>
    Stripe = 0,

    /// <summary>PayPal payment gateway (future).</summary>
    PayPal = 1,

    /// <summary>Paymob payment gateway (future — MENA region).</summary>
    Paymob = 2,

    /// <summary>Manual/offline payment (bank transfer, check, etc.).</summary>
    Manual = 3,
}
