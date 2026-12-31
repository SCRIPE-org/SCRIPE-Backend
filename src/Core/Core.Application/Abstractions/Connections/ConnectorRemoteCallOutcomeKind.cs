namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Outcome category reported by a single remote connector invocation attempt.
/// </summary>
public enum ConnectorRemoteCallOutcomeKind
{
    /// <summary>Provider confirmed successful execution.</summary>
    Succeeded = 0,

    /// <summary>Known transient failure safe for bounded backoff retry (e.g. HTTP 429 or 503).</summary>
    TransientRetryable = 1,

    /// <summary>
    /// Ambiguous timeout, socket reset after write, or unconfirmed response whose upstream
    /// execution status is unknown.
    /// </summary>
    UncertainPostSendFailure = 2,

    /// <summary>Permanent non-retryable provider rejection (e.g. 400/401/403/404/422 or SSRF block).</summary>
    PermanentFailure = 3,
}
