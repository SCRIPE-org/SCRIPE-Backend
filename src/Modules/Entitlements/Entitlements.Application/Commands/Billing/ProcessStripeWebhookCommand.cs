using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Command to process an incoming Stripe webhook event.
/// Contains the raw payload and signature for HMAC verification.
/// </summary>
public sealed record ProcessStripeWebhookCommand(
    string Payload,
    string SignatureHeader
) : IRequest<Result>;
