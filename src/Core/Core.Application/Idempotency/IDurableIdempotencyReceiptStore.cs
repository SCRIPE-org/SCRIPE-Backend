using Core.Application.Behaviors;

namespace Core.Application.Idempotency;

/// <summary>
/// Durable L2 persistence store for pipeline and module idempotency receipts.
/// Enforces schema-isolated storage with compound unique index on (TenantId, OperationName, KeyHash).
/// Coordinates with L1 cache (Redis/Memory) to provide durable replay beyond cache eviction (30-day TTL).
/// </summary>
public interface IDurableIdempotencyReceiptStore
{
    /// <summary>
    /// Retrieves a durable idempotency receipt by tenant scope, operation name, and SHA-256 key hash.
    /// </summary>
    Task<PipelineIdempotencyReceipt?> GetReceiptAsync(
        string tenantScope,
        string operationName,
        string keyHash,
        CancellationToken ct = default);

    /// <summary>
    /// Persists a committed idempotency receipt to durable storage.
    /// </summary>
    Task SaveReceiptAsync(
        string tenantScope,
        PipelineIdempotencyReceipt receipt,
        CancellationToken ct = default);

    /// <summary>
    /// Purges expired idempotency receipts older than the specified cutoff timestamp.
    /// Used by <c>IdempotencyReceiptPurgeJob</c> to enforce 30-day retention.
    /// </summary>
    Task<int> PurgeExpiredReceiptsAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default);
}
