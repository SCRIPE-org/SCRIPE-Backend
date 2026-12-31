namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Result of evaluating whether a connection snapshot permits a given <see cref="ConnectionOperationKind"/>.
/// </summary>
public sealed record ConnectionReadinessDecision(
    bool IsAllowed,
    ConnectionLifecycleState LifecycleState,
    ConnectionAuthState AuthState,
    ConnectionHealthStatus EffectiveHealthStatus,
    bool IsHealthStale,
    string DiagnosticCode
);
