namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Outcome reported by reconciling an uncertain connector operation against its pinned account.
/// </summary>
public enum ConnectorReconciliationStatus
{
    /// <summary>Provider records confirm the pinned operation completed upstream.</summary>
    ConfirmedSucceeded = 0,

    /// <summary>Provider records confirm the pinned operation was never applied.</summary>
    ConfirmedNotApplied = 1,

    /// <summary>Reconciliation call was itself inconclusive or temporarily unavailable.</summary>
    StillUnknown = 2,

    /// <summary>Reconciliation failed permanently due to mismatch, revocation, or policy denial.</summary>
    FailedPermanent = 3,
}
