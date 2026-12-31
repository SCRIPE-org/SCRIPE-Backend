namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Classifies an operation against a connection for lifecycle and pause gating per CON-DEC-06.
/// </summary>
public enum ConnectionOperationKind
{
    /// <summary>Starts a brand-new outbound action or webhook/payment dispatch.</summary>
    NewOutboundAction = 0,

    /// <summary>Completes or reconciles an already-initiated in-flight operation.</summary>
    InFlightReconciliation = 1,

    /// <summary>Reads local connection status or diagnostic metadata without outbound mutation.</summary>
    ReadMetadata = 2,
}
