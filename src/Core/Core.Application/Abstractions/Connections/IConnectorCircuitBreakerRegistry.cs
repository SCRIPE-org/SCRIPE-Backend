namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Per-(Tenant, Connection) circuit breaker registry isolating noisy or failing connections
/// from sibling tenants and connections per CON-DEC-08.
/// </summary>
public interface IConnectorCircuitBreakerRegistry
{
    /// <summary>Observes availability without reserving a half-open probe. Use TryBeginExecution to acquire.</summary>
    bool IsExecutionAllowed(Guid tenantId, Guid connectionId, DateTimeOffset utcNow);

    /// <summary>
    /// Attempts to begin an execution on <paramref name="connectionId"/>, setting
    /// <paramref name="probeId"/> to a unique ownership token only for the half-open probe.
    /// Pass that token on completion or release. Normal calls receive null.
    /// </summary>
    bool TryBeginExecution(
        Guid tenantId,
        Guid connectionId,
        DateTimeOffset utcNow,
        out Guid? probeId
    );

    /// <summary>
    /// Releases an unfinalized half-open probe slot (for example when pre-call gate rejection,
    /// permanent error, or cancellation prevented recording success or transient failure).
    /// </summary>
    void ReleaseHalfOpenProbe(Guid tenantId, Guid connectionId, Guid probeId);

    /// <summary>Resets failure count and closes the circuit on a successful operation.</summary>
    void RecordSuccess(
        Guid tenantId,
        Guid connectionId,
        DateTimeOffset utcNow,
        Guid? probeId = null
    );

    /// <summary>
    /// Records a transient outage failure and opens the circuit once
    /// <paramref name="failureThreshold"/> consecutive transient failures occur.
    /// </summary>
    bool RecordTransientFailure(
        Guid tenantId,
        Guid connectionId,
        int failureThreshold,
        TimeSpan openDuration,
        DateTimeOffset utcNow,
        Guid? probeId = null
    );
}
