using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Creates a Stripe Checkout Session for a tenant's pending subscription.
/// Admin sends the resulting URL to the tenant for payment.
///
/// Enhanced with:
/// - QR code generation (base64 data URI)
/// - Email dispatch to tenant admin
/// </summary>
public sealed record CreateCheckoutSessionCommand(
    string TenantId,
    string EditionId,
    string SubscriptionType,
    string? Currency,
    string? PromoCode,
    string SuccessUrl,
    string CancelUrl,
    /// <summary>When true, generates a QR code for the checkout URL.</summary>
    bool GenerateQrCode = false,
    /// <summary>When set, sends the payment link (and optional QR) to this email.</summary>
    string? SendToEmail = null,
    /// <summary>Tenant name for the email template.</summary>
    string? TenantName = null
) : ICommand<CheckoutSessionResponse>;
