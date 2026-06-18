using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

public interface IStripeWebhookEventProcessor
{
    Task<Result> ProcessAsync(
        WebhookVerificationResult verification,
        StripeEventLog eventLog,
        CancellationToken ct = default);
}
