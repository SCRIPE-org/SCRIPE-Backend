namespace Core.Domain.Enums;

/// <summary>Supported payment gateway providers.</summary>
public enum PaymentGatewayType
{
    /// <summary>Stripe payment gateway (direct / platform billing).</summary>
    Stripe = 0,

    /// <summary>PayPal payment gateway.</summary>
    PayPal = 1,

    /// <summary>Paymob payment gateway (MENA region).</summary>
    Paymob = 2,

    /// <summary>Manual/offline payment (bank transfer, check, etc.).</summary>
    Manual = 3,

    /// <summary>
    /// Stripe Connect marketplace payments (user → tenant via platform).
    /// Commission is collected instantly via application_fee_amount.
    /// </summary>
    StripeConnect = 4,
}
