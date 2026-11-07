using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Billing.CreatePaymentLink;

/// <summary>
/// Creates a reusable payment link for admin-assisted / "Contact Sales" flows.
/// Admin generates this link and shares it with the tenant to complete payment.
/// Unlike CheckoutSession (which creates a temporary Stripe-hosted page),
/// a PaymentLink is persistent and can be shared via email or chat.
/// </summary>
public sealed record CreatePaymentLinkCommand(
    string TenantId,
    string EditionId,
    string SubscriptionType,
    string? Currency
) : ICommand<PaymentLinkResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
