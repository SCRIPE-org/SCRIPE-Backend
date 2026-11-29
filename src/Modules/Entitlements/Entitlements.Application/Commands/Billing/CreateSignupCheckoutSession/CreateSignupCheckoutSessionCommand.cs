using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;

/// <summary>
/// Initiates a Stripe Checkout session for a new (pre-registration) signup.
/// Returns the hosted Stripe Checkout URL which the frontend redirects the user to.
/// </summary>
public sealed record CreateSignupCheckoutSessionCommand(
    string EditionId,
    string BillingCycle,
    string Currency,
    string ContactEmail,
    string? CompanyName,
    string? IdempotencyKey = null
) : ICommand<CreateSignupCheckoutSessionResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Public-safe checkout creation response.
/// The frontend stores CheckoutSessionId only as a polling reference; payment proof remains webhook status.
/// </summary>
public sealed record CreateSignupCheckoutSessionResponse(
    string CheckoutUrl,
    string CheckoutSessionId
);
