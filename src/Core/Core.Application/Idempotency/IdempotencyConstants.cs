namespace Core.Application.Idempotency;

/// <summary>
/// Canonical platform-wide constants for HTTP and CQRS idempotency transport,
/// replay signaling, and storage policies.
/// </summary>
public static class IdempotencyConstants
{
    /// <summary>
    /// Canonical HTTP request header carrying a client-supplied idempotency key (IETF draft standard).
    /// </summary>
    public const string HeaderName = "Idempotency-Key";

    /// <summary>
    /// Legacy alias header accepted as a fallback when <see cref="HeaderName"/> is omitted.
    /// </summary>
    public const string LegacyHeaderName = "X-Idempotency-Key";

    /// <summary>
    /// Canonical HTTP response header emitted (`"true"`) when a mutation response is served from an idempotent replay.
    /// </summary>
    public const string ReplayHeaderName = "Idempotency-Replayed";

    /// <summary>
    /// Backward-compatible alias for <see cref="ReplayHeaderName"/>.
    /// </summary>
    public const string ReplayedHeaderName = ReplayHeaderName;

    /// <summary>
    /// Legacy request nonce header accepted only by opt-in replay-protected endpoints.
    /// </summary>
    public const string NonceHeaderName = "X-Request-Nonce";

    /// <summary>
    /// <c>HttpContext.Items</c> key storing the normalized idempotency key extracted by <c>IdempotencyMiddleware</c>.
    /// </summary>
    public const string HttpContextKeyItem = "Scripe.Idempotency.Key";

    /// <summary>
    /// <c>HttpContext.Items</c> key storing the normalized request nonce extracted by <c>IdempotencyMiddleware</c>.
    /// </summary>
    public const string HttpContextNonceItem = "Scripe.Idempotency.Nonce";

    /// <summary>
    /// <c>HttpContext.Items</c> key tracking whether the current request produced an idempotent replay response.
    /// </summary>
    public const string HttpContextReplayedItem = "Scripe.Idempotency.Replayed";

    /// <summary>
    /// Maximum allowed character length for a client-supplied idempotency key.
    /// Aligns with database column definitions across all SQL providers (CatalogPricing, Finance, CRM).
    /// </summary>
    public const int MaxKeyLength = 120;

    /// <summary>
    /// Default retention window (24 hours) for idempotency receipts across all modules.
    /// </summary>
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(24);

    /// <summary>
    /// Default retention window (30 days) for durable L2 database idempotency receipts.
    /// </summary>
    public static readonly TimeSpan DefaultDurableRetention = TimeSpan.FromDays(30);

    /// <summary>
    /// Default lease duration for in-flight idempotency execution locks.
    /// </summary>
    public static readonly TimeSpan DefaultInFlightLockExpiry = TimeSpan.FromSeconds(30);
}
