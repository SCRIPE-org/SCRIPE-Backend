namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Lifecycle execution status of a journaled connector operation intent.
/// </summary>
public enum ConnectorOperationExecutionStatus
{
    /// <summary>Operation intent and pinned account persisted prior to remote execution.</summary>
    PendingIntent = 0,

    /// <summary>Remote operation succeeded or was confirmed applied via reconciliation.</summary>
    Succeeded = 1,

    /// <summary>Permanent non-retryable rejection (e.g. 4xx/auth/egress policy denial).</summary>
    FailedPermanent = 2,

    /// <summary>Transient retry budget exhausted without confirmation.</summary>
    FailedTransientExhausted = 3,

    /// <summary>
    /// Uncertain timeout or post-send failure; requires reconciliation against the same pinned
    /// connection and external account before any further action.
    /// </summary>
    UnknownOutcomeRequiresReconciliation = 4,

    /// <summary>Reconciliation proved the prior uncertain attempt never took effect upstream.</summary>
    ReconciledNotApplied = 5,

    /// <summary>Blocked locally before dispatch by lifecycle, pre-call gate, or policy.</summary>
    BlockedByPolicy = 6,
}
