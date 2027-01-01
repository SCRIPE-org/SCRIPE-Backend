namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Classifies the operational retry safety of an outbound connector call per CON-DEC-08.
/// </summary>
public enum ConnectorOperationSafety
{
    /// <summary>Read-only / side-effect-free operation safe for bounded transient retries.</summary>
    SafeRead = 0,

    /// <summary>
    /// Mutating write protected by a non-empty idempotency key; safe to retry known pre-commit
    /// transient failures, but never retries uncertain post-send outcomes blindly.
    /// </summary>
    IdempotentWrite = 1,

    /// <summary>
    /// Sensitive write without safe blind retry semantics; stops immediately into reconciliation
    /// on transient or uncertain post-send failures.
    /// </summary>
    UnknownEffectSensitiveWrite = 2,
}
