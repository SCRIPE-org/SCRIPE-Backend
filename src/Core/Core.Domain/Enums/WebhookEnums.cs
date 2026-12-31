namespace Core.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Webhook Scope component within the identity, billing, or system layers.
/// </summary>
public enum WebhookScope
{
    PlatformOnly = 0, // System-scoped: only events with no tenant context
    AllTenants = 1, // System-scoped: firehose — all events from all tenants + platform
    TenantOnly = 2, // Tenant-scoped: only this tenant's events
    TenantWithChildren = 3, // Tenant-scoped: this tenant + all descendant tenants
}

/// <summary>
/// Delivery lifecycle status for a webhook event dispatch.
///
/// Flow:
///   Pending → Delivered       (HTTP 2xx on first or any retry attempt)
///   Pending → Retrying        (failed, scheduled for next retry)
///   Retrying → Delivered      (retry succeeded)
///   Retrying → DeadLettered   (all retries exhausted)
///   DeadLettered → Retrying   (user triggered manual replay)
/// </summary>
public enum DeliveryStatus
{
    /// <summary>Queued, not yet attempted.</summary>
    Pending = 0,

    /// <summary>Delivered successfully (HTTP 2xx received).</summary>
    Delivered = 1,

    /// <summary>Failed, scheduled for next retry.</summary>
    Retrying = 2,

    /// <summary>All retries exhausted — permanently failed, awaiting manual replay or dismiss.</summary>
    DeadLettered = 3,

    /// <summary>Retries exhausted with dead-lettering disabled — permanently failed and excluded from dead-letter replay.</summary>
    Failed = 4,
}

/// <summary>
/// Retry backoff strategy governing <c>NextRetryAt</c> spacing for retryable delivery failures.
/// </summary>
public enum WebhookRetryBackoffStrategy
{
    /// <summary>Exponential doubling: <c>initial * 2^(attempt - 1)</c> capped at max delay.</summary>
    Exponential = 0,

    /// <summary>Linear scaling: <c>initial * attempt</c> capped at max delay.</summary>
    Linear = 1,

    /// <summary>Constant spacing: <c>initial</c> capped at max delay.</summary>
    Fixed = 2,
}

/// <summary>
/// Strict parsing helpers for <see cref="WebhookRetryBackoffStrategy"/>.
/// </summary>
public static class WebhookRetryBackoffStrategyExtensions
{
    /// <summary>
    /// Parses a named retry backoff strategy strictly, rejecting numeric strings and undefined values.
    /// </summary>
    public static bool TryParseStrict(string? raw, out WebhookRetryBackoffStrategy strategy)
    {
        strategy = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (trimmed.All(c => char.IsAsciiDigit(c) || c == '-' || c == '+'))
            return false;

        if (!Enum.TryParse<WebhookRetryBackoffStrategy>(trimmed, ignoreCase: true, out var parsed))
            return false;

        if (!Enum.IsDefined(parsed))
            return false;

        strategy = parsed;
        return true;
    }
}

/// <summary>
/// Execution environment bound to a <c>WebhookSubscription</c> at creation time.
/// Persisted as an integer defaulting to <see cref="Production"/> for backward compatibility
/// with existing subscriptions, and immutable after creation.
/// </summary>
public enum WebhookEnvironment
{
    /// <summary>Production host webhooks.</summary>
    Production = 0,

    /// <summary>Staging host webhooks.</summary>
    Staging = 1,

    /// <summary>Development host webhooks.</summary>
    Development = 2,
}

/// <summary>
/// Strict parsing helpers for <see cref="WebhookEnvironment"/>.
/// Host matching always compares the persisted column against host runtime configuration,
/// never deriving environment from URL, name, or description.
/// </summary>
public static class WebhookEnvironmentExtensions
{
    /// <summary>
    /// Parses a named environment value strictly, rejecting numeric strings (such as <c>"0"</c>
    /// or <c>"99"</c>) and undefined values so configuration and query filters always fail closed.
    /// </summary>
    public static bool TryParseStrict(string? raw, out WebhookEnvironment environment)
    {
        environment = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (trimmed.All(c => char.IsAsciiDigit(c) || c == '-' || c == '+'))
            return false;

        if (!Enum.TryParse<WebhookEnvironment>(trimmed, ignoreCase: true, out var parsed))
            return false;

        if (!Enum.IsDefined(parsed))
            return false;

        environment = parsed;
        return true;
    }
}
