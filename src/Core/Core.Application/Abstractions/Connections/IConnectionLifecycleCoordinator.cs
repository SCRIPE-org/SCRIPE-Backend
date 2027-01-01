using Core.Application.Common;

namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Governs independent 3-dimensional connection lifecycle, authorization, and health
/// transitions plus same-account re-authorization vs governed relink per CON-DEC-06.
/// </summary>
public interface IConnectionLifecycleCoordinator
{
    /// <summary>
    /// Evaluates whether <paramref name="snapshot"/> permits <paramref name="operationKind"/>,
    /// computing stale-aware effective health without allowing health to override authority.
    /// </summary>
    ConnectionReadinessDecision EvaluateOperationReadiness(
        ConnectionStateSnapshot snapshot,
        ConnectionOperationKind operationKind,
        DateTimeOffset? utcNow = null
    );

    /// <summary>
    /// Records a passive health observation without mutating <see cref="ConnectionLifecycleState"/>
    /// or <see cref="ConnectionAuthState"/>.
    /// </summary>
    ConnectionStateSnapshot RecordHealthObservation(
        ConnectionStateSnapshot current,
        ConnectionHealthObservation observation
    );

    /// <summary>
    /// Transitions <see cref="ConnectionLifecycleState"/> with terminal-state and auth guards.
    /// </summary>
    Result<ConnectionStateSnapshot> TransitionLifecycle(
        ConnectionStateSnapshot current,
        ConnectionLifecycleState targetState,
        string? diagnosticCode = null
    );

    /// <summary>
    /// Updates <see cref="ConnectionAuthState"/> independently of lifecycle state.
    /// </summary>
    Result<ConnectionStateSnapshot> MarkAuthState(
        ConnectionStateSnapshot current,
        ConnectionAuthState targetAuthState,
        string? diagnosticCode = null
    );

    /// <summary>
    /// Completes re-authorization for an existing binding when the authenticated external account
    /// matches; rejects account swaps with a governed-relink conflict instead of mutating in place.
    /// </summary>
    Result<ConnectionStateSnapshot> CompleteReauthorization(
        ConnectionStateSnapshot current,
        string authenticatedExternalAccountId,
        DateTimeOffset? utcNow = null
    );
}
