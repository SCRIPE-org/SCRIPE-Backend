using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Infrastructure.Payment;

/// <summary>Normalized result from one pinned commission payment provider.</summary>
public sealed record CommissionGatewayChargeResult(
    CommissionGatewayChargeOutcome Outcome,
    string? TransactionId = null,
    string? OrderId = null,
    string? FailureReason = null);

/// <summary>Provider-neutral payment outcome used by commission orchestration.</summary>
public enum CommissionGatewayChargeOutcome
{
    /// <summary>Provider confirmed payment success.</summary>
    Succeeded = 1,

    /// <summary>Provider conclusively declined payment.</summary>
    Declined = 2,

    /// <summary>Provider outcome remains uncertain.</summary>
    Unknown = 3,

    /// <summary>No charge started and the same durable attempt can safely retry.</summary>
    Retryable = 4,
}

/// <summary>Executes or reconciles a durable attempt for one payment gateway.</summary>
public interface ICommissionChargeGateway
{
    /// <summary>Gateway handled by this executor.</summary>
    PaymentGatewayType Gateway { get; }

    /// <summary>
    /// Advances the pinned provider attempt. Implementations must durably record a
    /// possible charge before sending any request that can move customer funds.
    /// </summary>
    Task<CommissionGatewayChargeResult> ExecuteAsync(
        CommissionInvoice invoice,
        CommissionChargeAttempt attempt,
        string gatewayCustomerId,
        CancellationToken cancellationToken = default);
}
