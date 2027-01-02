namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Administrative operational lifecycle state of a connector connection, independent from
/// authorization state (<see cref="ConnectionAuthState"/>) and runtime health
/// (<see cref="ConnectionHealthStatus"/>) per CON-DEC-06.
/// </summary>
public enum ConnectionLifecycleState
{
    /// <summary>Connection has been configured but not yet activated for live traffic.</summary>
    Configured = 0,

    /// <summary>Connection is active and permitted for new outbound actions.</summary>
    Active = 1,

    /// <summary>
    /// Temporarily paused: blocks new outbound actions while still permitting in-flight
    /// reconciliation and metadata inspection.
    /// </summary>
    Paused = 2,

    /// <summary>Administratively suspended: blocks all outbound actions and reconciliation.</summary>
    Suspended = 3,

    /// <summary>Terminal retired state; cannot return to active service.</summary>
    Retired = 4,
}
