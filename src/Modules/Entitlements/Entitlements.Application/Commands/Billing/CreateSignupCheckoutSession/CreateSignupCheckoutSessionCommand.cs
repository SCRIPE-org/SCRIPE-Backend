using AstraFlow.Mediator;
using Core.Application.Common;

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
    string? CompanyName
) : ICommand<CreateSignupCheckoutSessionResponse>;

/// <summary>
/// Public-safe checkout creation response.
/// The frontend stores CheckoutSessionId only as a polling reference; payment proof remains webhook status.
/// </summary>
public sealed record CreateSignupCheckoutSessionResponse(
    string CheckoutUrl,
    string CheckoutSessionId
);
