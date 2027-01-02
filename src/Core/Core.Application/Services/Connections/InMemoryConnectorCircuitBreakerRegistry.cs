using System.Collections.Concurrent;
using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

/// <summary>
/// Thread-safe per-(Tenant, Connection) circuit breaker isolating consecutive transient provider
/// outages from sibling connections and tenants per CON-DEC-08.
/// </summary>
public sealed class InMemoryConnectorCircuitBreakerRegistry : IConnectorCircuitBreakerRegistry
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid ConnectionId), BreakerState> _states =
        new();

    /// <inheritdoc />
    public bool IsExecutionAllowed(Guid tenantId, Guid connectionId, DateTimeOffset utcNow)
    {
        if (tenantId == Guid.Empty || connectionId == Guid.Empty)
            return false;

        if (!_states.TryGetValue((tenantId, connectionId), out var state))
            return true;

        lock (state.Gate)
        {
            return state.OpenUntilUtc is null
                || (utcNow >= state.OpenUntilUtc.Value && !state.ProbeId.HasValue);
        }
    }

    /// <inheritdoc />
    public bool TryBeginExecution(
        Guid tenantId,
        Guid connectionId,
        DateTimeOffset utcNow,
        out Guid? probeId
    )
    {
        probeId = null;
        if (tenantId == Guid.Empty || connectionId == Guid.Empty)
            return false;

        if (!_states.TryGetValue((tenantId, connectionId), out var state))
            return true;

        lock (state.Gate)
        {
            if (state.OpenUntilUtc is null)
                return true;

            if (utcNow < state.OpenUntilUtc.Value)
                return false;

            if (state.ProbeId.HasValue)
                return false;

            probeId = Guid.NewGuid();
            state.ProbeId = probeId;
            return true;
        }
    }

    /// <inheritdoc />
    public void ReleaseHalfOpenProbe(Guid tenantId, Guid connectionId, Guid probeId)
    {
        if (tenantId == Guid.Empty || connectionId == Guid.Empty)
            return;

        if (!_states.TryGetValue((tenantId, connectionId), out var state))
            return;

        lock (state.Gate)
        {
            if (state.ProbeId == probeId)
                state.ProbeId = null;
        }
    }

    /// <inheritdoc />
    public void RecordSuccess(
        Guid tenantId,
        Guid connectionId,
        DateTimeOffset utcNow,
        Guid? probeId = null
    )
    {
        if (tenantId == Guid.Empty || connectionId == Guid.Empty)
            return;

        if (!_states.TryGetValue((tenantId, connectionId), out var state))
            return;

        lock (state.Gate)
        {
            if (!state.CanComplete(probeId))
                return;

            state.ConsecutiveFailures = 0;
            state.OpenUntilUtc = null;
            state.ProbeId = null;
        }
    }

    /// <inheritdoc />
    public bool RecordTransientFailure(
        Guid tenantId,
        Guid connectionId,
        int failureThreshold,
        TimeSpan openDuration,
        DateTimeOffset utcNow,
        Guid? probeId = null
    )
    {
        if (tenantId == Guid.Empty || connectionId == Guid.Empty)
            return true;

        var normalizedThreshold = Math.Max(1, failureThreshold);
        var normalizedDuration = openDuration > TimeSpan.Zero ? openDuration : TimeSpan.FromSeconds(5);

        var state = _states.GetOrAdd((tenantId, connectionId), static _ => new BreakerState());
        lock (state.Gate)
        {
            if (!state.CanComplete(probeId))
                return true;

            if (probeId.HasValue)
            {
                state.ProbeId = null;
                state.ConsecutiveFailures = normalizedThreshold;
                state.OpenUntilUtc = utcNow + normalizedDuration;
                return true;
            }

            state.ConsecutiveFailures++;
            if (state.ConsecutiveFailures >= normalizedThreshold)
            {
                state.OpenUntilUtc = utcNow + normalizedDuration;
                return true;
            }

            return false;
        }
    }

    private sealed class BreakerState
    {
        public object Gate { get; } = new();
        public int ConsecutiveFailures { get; set; }
        public DateTimeOffset? OpenUntilUtc { get; set; }
        public Guid? ProbeId { get; set; }

        // Once open, only the current probe can finalize the circuit. Earlier normal
        // requests and stale probes must not close, release or extend its cooldown.
        public bool CanComplete(Guid? probeId) =>
            OpenUntilUtc.HasValue ? probeId.HasValue && ProbeId == probeId : !probeId.HasValue;
    }
}
