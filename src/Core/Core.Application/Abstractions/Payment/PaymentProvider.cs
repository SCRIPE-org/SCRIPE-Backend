namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Supported payment gateway providers.
/// Configure via appsettings.json: "Payment:Provider"
///
/// To add a new provider:
/// 1. Add enum value here
/// 2. Create implementation of <see cref="IPaymentGateway"/>
/// 3. Register in <see cref="IPaymentGatewayFactory"/>
/// 4. Add provider-specific settings class
/// </summary>
public enum PaymentProvider
{
    /// <summary>Manual/offline billing (no gateway integration)</summary>
    Manual = 0,

    /// <summary>Stripe — default provider. Full support for subscriptions, checkout, webhooks.</summary>
    Stripe = 1,

    /// <summary>PayPal — supports checkout sessions and subscriptions.</summary>
    PayPal = 2,

    /// <summary>Paymob — popular in MENA region. Supports card payments and mobile wallets.</summary>
    Paymob = 3,

    /// <summary>Paddle — merchant of record. Handles tax and compliance.</summary>
    Paddle = 4,

    /// <summary>Razorpay — popular in India. Supports UPI, cards, netbanking.</summary>
    Razorpay = 5,
}
