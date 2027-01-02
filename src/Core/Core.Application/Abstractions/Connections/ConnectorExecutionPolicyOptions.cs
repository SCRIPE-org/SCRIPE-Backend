namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Unified bounded retry, backoff, Retry-After cap, and per-connection circuit breaker policy
/// options per CON-DEC-08.
/// </summary>
public sealed record ConnectorExecutionPolicyOptions
{
    /// <summary>Default maximum attempts across the single unified execution budget.</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Base delay before exponential backoff and jitter.</summary>
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Upper bound for computed exponential backoff delays.</summary>
    public TimeSpan MaxBackoffDelay { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Strict upper bound clamping provider HTTP 429 Retry-After headers.</summary>
    public TimeSpan MaxRetryAfter { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Additive jitter fraction in [0.0, 0.5] applied over exponential backoff.</summary>
    public double MaxJitterFraction { get; init; } = 0.25;

    /// <summary>Consecutive transient failures required to open a per-connection circuit breaker.</summary>
    public int CircuitFailureThreshold { get; init; } = 5;

    /// <summary>Cooldown period before an open circuit permits a half-open probe.</summary>
    public TimeSpan CircuitOpenDuration { get; init; } = TimeSpan.FromSeconds(30);
}
