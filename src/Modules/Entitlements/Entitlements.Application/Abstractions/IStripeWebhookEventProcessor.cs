using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Interface defining operations for stripe webhook event processor.
/// </summary>
public interface IStripeWebhookEventProcessor
{
    Task<Result> ProcessAsync(
        WebhookVerificationResult verification,
        StripeEventLog eventLog,
        CancellationToken ct = default);
}
