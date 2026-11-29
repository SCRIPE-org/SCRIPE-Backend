namespace Core.Application.Idempotency;

/// <summary>
/// Marker contract for CQRS commands that participate in platform idempotency.
/// Commands implementing this contract have their <see cref="IdempotencyKey"/> automatically
/// hydrated from the ambient <see cref="IIdempotencyContext"/> by <c>IdempotencyBehavior</c>
/// prior to validation and handler execution.
/// </summary>
public interface IIdempotentCommand
{
    /// <summary>
    /// Client-supplied idempotency key (from <c>Idempotency-Key</c> or <c>X-Idempotency-Key</c>),
    /// or <c>null</c> when none was supplied.
    /// </summary>
    string? IdempotencyKey { get; }

    /// <summary>
    /// Whether this command also accepts the legacy <c>X-Request-Nonce</c> header as a fallback
    /// when <c>Idempotency-Key</c> and <c>X-Idempotency-Key</c> are absent.
    /// Defaults to <c>false</c>.
    /// </summary>
    bool AllowNonceFallback => false;

    /// <summary>
    /// Whether the command handler persists its own module-scoped idempotency receipt inside its
    /// database transaction (e.g., <c>CrmIdempotencyReceipt</c>, <c>VenueIdempotencyReceipt</c>,
    /// <c>PaymentIdempotencyRecord</c>). When <c>false</c>, <c>IdempotencyBehavior</c> enforces
    /// idempotency automatically at the pipeline level.
    /// Defaults to <c>true</c> for commands with explicit <see cref="IdempotencyKey"/> properties.
    /// </summary>
    bool UsesModuleReceiptStore => false;

    /// <summary>
    /// Whether this command strictly requires an idempotency key when invoked via external HTTP endpoints.
    /// When true, an omitted key results in a validation failure (HTTP 400 Bad Request).
    /// Defaults to false so webhooks, public signups, background workers, and internal callers are not broken.
    /// </summary>
    bool RequiresIdempotencyKey => false;

    /// <summary>
    /// Whether the idempotency behavior should execute the handler outside a database transaction
    /// (for commands that stream blob I/O or external storage uploads before writing the receipt).
    /// Defaults to <c>false</c>.
    /// </summary>
    bool BypassBusinessTransaction => false;

    /// <summary>
    /// Whether the response from this command is safe to cache and replay from the idempotency receipt store.
    /// When false (e.g., file streams, image uploads, non-cacheable binary payloads, or tokens/secrets), the pipeline executes the handler
    /// without serializing or caching the response payload in the receipt store.
    /// Automatically evaluates to false if the command implements <see cref="IContainsSecretsInResponse"/>.
    /// Defaults to true otherwise.
    /// </summary>
    bool IsResponseCacheable => this is not IContainsSecretsInResponse;
}

/// <summary>
/// Contract for command response payloads that carry an explicit idempotent replay indicator.
/// When <see cref="IsReplay"/> is <c>true</c>, <c>IdempotencyBehavior</c> and <c>IdempotencyResultFilter</c>
/// automatically mark the <see cref="Core.Application.Common.Result"/> and HTTP response with
/// <c>Idempotency-Replayed: true</c>.
/// </summary>
public interface IIdempotentReplayResult
{
    /// <summary>
    /// True when the response payload was reconstructed from a previously committed idempotency receipt.
    /// </summary>
    bool IsReplay { get; }
}

/// <summary>
/// Optional contract for commands containing non-JSON payloads (such as seekable <see cref="System.IO.Stream"/>s)
/// to supply a deterministic SHA-256 request payload fingerprint for idempotency conflict detection.
/// </summary>
public interface ICustomIdempotencyFingerprint
{
    /// <summary>Computes a canonical lowercase hexadecimal SHA-256 payload digest.</summary>
    string ComputePayloadHash();
}
