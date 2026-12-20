using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing.CreateCheckoutSession;

/// <summary>
/// Creates a checkout session for a tenant's pending subscription via the
/// configured payment gateway (Stripe, PayPal, or Paymob).
///
/// Gateway resolution order:
/// 1. Explicit GatewayOverride (if provided)
/// 2. Subscription's existing PaymentGateway (if already set)
/// 3. Tenant-level override (via IPaymentGatewayResolver)
/// 4. Global default gateway (from PaymentGateways config)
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
    string? TenantName = null,
    /// <summary>Explicitly select a gateway, overriding tenant/global defaults.</summary>
    PaymentGatewayType? GatewayOverride = null,
    /// <summary>Optional caller-supplied idempotency key forwarded to the payment gateway.</summary>
    string? IdempotencyKey = null
)
    : ICommand<CheckoutSessionResponse>,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "billing.manage";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}
