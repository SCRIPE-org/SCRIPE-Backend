using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Creates a Stripe Checkout Session for a tenant's pending subscription.
/// Admin sends the resulting URL to the tenant for payment.
/// </summary>
public sealed record CreateCheckoutSessionCommand(
    string TenantId,
    string EditionId,
    string SubscriptionType,
    string? Currency,
    string? PromoCode,
    string SuccessUrl,
    string CancelUrl
) : ICommand<CheckoutSessionResponse>;
