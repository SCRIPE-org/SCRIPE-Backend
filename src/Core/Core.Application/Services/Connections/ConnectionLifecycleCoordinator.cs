using Core.Application.Abstractions.Connections;
using Core.Application.Common;

namespace Core.Application.Services.Connections;

/// <summary>
/// Coordinates independent Lifecycle, Auth, and Health dimensions for connector bindings per
/// CON-DEC-06, preventing passive health from overriding authority and enforcing governed relinks.
/// </summary>
public sealed class ConnectionLifecycleCoordinator : IConnectionLifecycleCoordinator
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new <see cref="ConnectionLifecycleCoordinator"/>.</summary>
    public ConnectionLifecycleCoordinator(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public ConnectionReadinessDecision EvaluateOperationReadiness(
        ConnectionStateSnapshot snapshot,
        ConnectionOperationKind operationKind,
        DateTimeOffset? utcNow = null
    )
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var now = utcNow ?? _timeProvider.GetUtcNow();
        var isHealthStale = IsHealthStale(snapshot.Health, now);
        var effectiveHealth = isHealthStale
            ? ConnectionHealthStatus.Unknown
            : snapshot.Health.Status;

        // 1. Hard terminal / administrative / authorization authority gates first.
        // Passive health telemetry (even Healthy) NEVER overrides these states.
        if (snapshot.LifecycleState == ConnectionLifecycleState.Retired)
        {
            return Denied(
                snapshot,
                effectiveHealth,
                isHealthStale,
                "Connector.ConnectionRetired"
            );
        }

        if (snapshot.LifecycleState == ConnectionLifecycleState.Suspended)
        {
            return Denied(
                snapshot,
                effectiveHealth,
                isHealthStale,
                "Connector.ConnectionSuspended"
            );
        }

        if (snapshot.AuthState != ConnectionAuthState.Authorized)
        {
            var authDenialCode = snapshot.AuthState switch
            {
                ConnectionAuthState.Revoked => "Connector.AuthRevoked",
                ConnectionAuthState.ReauthRequired => "Connector.ReauthRequired",
                ConnectionAuthState.Pending => "Connector.AuthPending",
                _ => "Connector.UnsupportedState",
            };
            return Denied(snapshot, effectiveHealth, isHealthStale, authDenialCode);
        }

        // 2. Explicit allowlist over known Lifecycle states (fail closed on unrecognized values).
        switch (snapshot.LifecycleState)
        {
            case ConnectionLifecycleState.Configured:
                return operationKind == ConnectionOperationKind.ReadMetadata
                    ? Allowed(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.AllowedConfiguredMetadataRead"
                    )
                    : Denied(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.LifecycleNotActivated"
                    );

            case ConnectionLifecycleState.Paused:
                return operationKind switch
                {
                    ConnectionOperationKind.NewOutboundAction => Denied(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.ConnectionPaused"
                    ),
                    ConnectionOperationKind.InFlightReconciliation => Allowed(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.AllowedPausedInFlightReconciliation"
                    ),
                    ConnectionOperationKind.ReadMetadata => Allowed(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.AllowedPausedMetadataRead"
                    ),
                    _ => Denied(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.UnsupportedOperationKind"
                    ),
                };

            case ConnectionLifecycleState.Active:
                if (
                    operationKind
                    is not (
                        ConnectionOperationKind.NewOutboundAction
                        or ConnectionOperationKind.InFlightReconciliation
                        or ConnectionOperationKind.ReadMetadata
                    )
                )
                {
                    return Denied(
                        snapshot,
                        effectiveHealth,
                        isHealthStale,
                        "Connector.UnsupportedOperationKind"
                    );
                }

                // 3. Active + Authorized: degraded or stale health stays permitted and surfaces
                // accurate EffectiveHealthStatus / IsHealthStale telemetry to callers.
                var allowedCode = effectiveHealth switch
                {
                    ConnectionHealthStatus.Degraded => "Connector.AllowedDegradedHealth",
                    ConnectionHealthStatus.Unavailable => "Connector.AllowedUnavailableHealth",
                    ConnectionHealthStatus.Unknown when isHealthStale => "Connector.AllowedStaleHealth",
                    _ => "Connector.Allowed",
                };

                return Allowed(snapshot, effectiveHealth, isHealthStale, allowedCode);

            default:
                return Denied(
                    snapshot,
                    effectiveHealth,
                    isHealthStale,
                    "Connector.UnsupportedState"
                );
        }
    }

    /// <inheritdoc />
    public ConnectionStateSnapshot RecordHealthObservation(
        ConnectionStateSnapshot current,
        ConnectionHealthObservation observation
    )
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(observation);

        // Strictly orthogonal: health telemetry never mutates LifecycleState or AuthState.
        return current with
        {
            Health = observation,
            UpdatedAtUtc = _timeProvider.GetUtcNow(),
        };
    }

    /// <inheritdoc />
    public Result<ConnectionStateSnapshot> TransitionLifecycle(
        ConnectionStateSnapshot current,
        ConnectionLifecycleState targetState,
        string? diagnosticCode = null
    )
    {
        ArgumentNullException.ThrowIfNull(current);

        if (
            current.LifecycleState == ConnectionLifecycleState.Retired
            && targetState != ConnectionLifecycleState.Retired
        )
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Conflict(
                    "Connector.RetiredStateIsTerminal",
                    "A retired connection cannot be reactivated; create or link a new connection."
                )
            );
        }

        if (
            targetState == ConnectionLifecycleState.Active
            && current.AuthState != ConnectionAuthState.Authorized
        )
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Conflict(
                    "Connector.CannotActivateWithoutAuthorization",
                    "Connection cannot transition to Active while AuthState is not Authorized."
                )
            );
        }

        return Result.Success(
            current with
            {
                LifecycleState = targetState,
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                DiagnosticCode = diagnosticCode ?? current.DiagnosticCode,
            }
        );
    }

    /// <inheritdoc />
    public Result<ConnectionStateSnapshot> MarkAuthState(
        ConnectionStateSnapshot current,
        ConnectionAuthState targetAuthState,
        string? diagnosticCode = null
    )
    {
        ArgumentNullException.ThrowIfNull(current);

        if (
            current.LifecycleState == ConnectionLifecycleState.Retired
            && targetAuthState == ConnectionAuthState.Authorized
        )
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Conflict(
                    "Connector.RetiredConnectionCannotReauthorize",
                    "A retired connection cannot be re-authorized."
                )
            );
        }

        return Result.Success(
            current with
            {
                AuthState = targetAuthState,
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                DiagnosticCode = diagnosticCode ?? current.DiagnosticCode,
            }
        );
    }

    /// <inheritdoc />
    public Result<ConnectionStateSnapshot> CompleteReauthorization(
        ConnectionStateSnapshot current,
        string authenticatedExternalAccountId,
        DateTimeOffset? utcNow = null
    )
    {
        ArgumentNullException.ThrowIfNull(current);

        if (current.LifecycleState == ConnectionLifecycleState.Retired)
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Conflict(
                    "Connector.RetiredConnectionCannotReauthorize",
                    "A retired connection cannot be re-authorized."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(authenticatedExternalAccountId))
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Validation(
                    "Connector.ExternalAccountRequired",
                    "Authenticated external account identifier is required to complete re-authorization."
                )
            );
        }

        var normalizedAccount = authenticatedExternalAccountId.Trim();
        if (
            !string.Equals(
                current.ExternalAccountId,
                normalizedAccount,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return Result.Failure<ConnectionStateSnapshot>(
                Error.Conflict(
                    "Connector.GovernedRelinkRequired",
                    "Authenticated external account differs from the bound connection account; governed relink is required."
                )
            );
        }

        return Result.Success(
            current with
            {
                AuthState = ConnectionAuthState.Authorized,
                UpdatedAtUtc = utcNow ?? _timeProvider.GetUtcNow(),
                DiagnosticCode = "Connector.ReauthorizedSameAccount",
            }
        );
    }

    private static bool IsHealthStale(ConnectionHealthObservation health, DateTimeOffset now) =>
        health.Status == ConnectionHealthStatus.Unknown
        || health.FreshnessTtl <= TimeSpan.Zero
        || health.ObservedAtUtc + health.FreshnessTtl <= now;

    private static ConnectionReadinessDecision Allowed(
        ConnectionStateSnapshot snapshot,
        ConnectionHealthStatus effectiveHealth,
        bool isHealthStale,
        string code
    ) =>
        new(
            IsAllowed: true,
            snapshot.LifecycleState,
            snapshot.AuthState,
            effectiveHealth,
            isHealthStale,
            code
        );

    private static ConnectionReadinessDecision Denied(
        ConnectionStateSnapshot snapshot,
        ConnectionHealthStatus effectiveHealth,
        bool isHealthStale,
        string code
    ) =>
        new(
            IsAllowed: false,
            snapshot.LifecycleState,
            snapshot.AuthState,
            effectiveHealth,
            isHealthStale,
            code
        );
}
