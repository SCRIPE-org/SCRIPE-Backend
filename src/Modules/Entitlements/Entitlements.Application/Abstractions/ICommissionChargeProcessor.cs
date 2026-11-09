namespace Entitlements.Application.Abstractions;

/// <summary>
/// Safely advances one commission invoice through its durable provider charge lifecycle.
/// </summary>
public interface ICommissionChargeProcessor
{
    /// <summary>
    /// Processes or reconciles the current charge attempt without creating duplicate provider charges.
    /// </summary>
    /// <param name="invoiceId">Commission invoice identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Durable processing outcome.</returns>
    Task<CommissionChargeProcessingResult> ProcessAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default
    );
}

/// <summary>Outcome returned after safely advancing a commission invoice.</summary>
/// <summary>
/// Represents the CommissionChargeProcessingResult type.
/// </summary>
public sealed record CommissionChargeProcessingResult(
    CommissionChargeProcessingStatus Status,
    string? Reason = null,
    bool StateChanged = false
)
{
    /// <summary>Creates a successful paid outcome.</summary>
    public static CommissionChargeProcessingResult Paid(bool stateChanged = false) =>
        new(CommissionChargeProcessingStatus.Paid, StateChanged: stateChanged);

    /// <summary>Creates a confirmed decline outcome.</summary>
    public static CommissionChargeProcessingResult Declined(string? reason) =>
        new(CommissionChargeProcessingStatus.Declined, reason);

    /// <summary>Creates an outcome that requires provider reconciliation before retry.</summary>
    public static CommissionChargeProcessingResult AwaitingReconciliation(string? reason) =>
        new(CommissionChargeProcessingStatus.AwaitingReconciliation, reason);

    /// <summary>Creates a non-charge outcome for terminal, premature, or unsupported work.</summary>
    public static CommissionChargeProcessingResult Skipped(string? reason) =>
        new(CommissionChargeProcessingStatus.Skipped, reason);
}

/// <summary>High-level durable commission charge outcomes.</summary>
/// <summary>
/// Represents the CommissionChargeProcessingStatus type.
/// </summary>
public enum CommissionChargeProcessingStatus
{
    /// <summary>Invoice payment is durably completed.</summary>
    Paid = 1,

    /// <summary>Provider conclusively declined the charge.</summary>
    Declined = 2,

    /// <summary>Provider outcome is unknown and charging must pause.</summary>
    AwaitingReconciliation = 3,

    /// <summary>No provider call was required or allowed.</summary>
    Skipped = 4,
}
