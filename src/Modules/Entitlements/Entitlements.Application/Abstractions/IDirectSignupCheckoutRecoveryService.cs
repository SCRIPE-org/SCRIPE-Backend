using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Fulfills paid direct signup checkout sessions recovered from trusted gateway read-back.
/// </summary>
public interface IDirectSignupCheckoutRecoveryService
{
    Task<Result> RecoverPaidSessionAsync(
        PendingSignupSession pendingSession,
        GatewayCheckoutSessionInfo gatewaySession,
        bool retryProcessingWithoutTenant,
        CancellationToken ct = default
    );
}
