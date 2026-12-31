namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Per-(Tenant, Connection) circuit breaker registry isolating noisy or failing connections
/// from sibling tenants and connections per CON-DEC-08.
/// </summary>
public interface IConnectorCircuitBreakerRegistry
{
    /// <summary>Returns <see langword="true"/> when calls may proceed (Closed or Half-Open probe).</summary>
    bool IsExecutionAllowed(Guid tenantId, Guid connectionId, DateTimeOffset utcNow);

    /// <summary>Resets failure count and closes the circuit on a successful operation.</summary>
    void RecordSuccess(Guid tenantId, Guid connectionId, DateTimeOffset utcNow);

    /// <summary>
    /// Records a transient outage failure and opens the circuit once
    /// <paramref name="failureThreshold"/> consecutive transient failures occur.
    /// </summary>
    bool RecordTransientFailure(
        Guid tenantId,
        Guid connectionId,
        int failureThreshold,
        TimeSpan openDuration,
        DateTimeOffset utcNow
    );
}
