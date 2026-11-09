using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling stripe webhook event processor actions.
/// </summary>
public interface IStripeWebhookEventProcessor
{
    Task<Result> ProcessAsync(
        WebhookVerificationResult verification,
        StripeEventLog eventLog,
        CancellationToken ct = default
    );
}
