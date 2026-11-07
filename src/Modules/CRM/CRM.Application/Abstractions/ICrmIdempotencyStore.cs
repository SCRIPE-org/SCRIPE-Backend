using CRM.Domain.Entities;

namespace CRM.Application.Abstractions;

/// <summary>
/// Store for mutating operation idempotency receipts.
/// Enforces exactly-once execution semantics on mutating HTTP endpoints.
/// </summary>
public interface ICrmIdempotencyStore
{
    /// <summary>
    /// Retrieves an existing idempotency receipt for the given tenant, operation, and key hash.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="operationKey">Logical operation key.</param>
    /// <param name="idempotencyKeyHash">SHA-256 hash of Idempotency-Key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Existing receipt if found; otherwise null.</returns>
    Task<CrmIdempotencyReceipt?> GetReceiptAsync(
        Guid tenantId,
        string operationKey,
        string idempotencyKeyHash,
        CancellationToken ct = default);

    /// <summary>
    /// Adds a new idempotency receipt to the unit of work change tracker.
    /// </summary>
    /// <param name="receipt">Idempotency receipt to track.</param>
    void AddReceipt(CrmIdempotencyReceipt receipt);

    /// <summary>
    /// Persists a completed operation receipt immediately to the store.
    /// </summary>
    /// <param name="receipt">Completed idempotency receipt.</param>
    /// <param name="ct">Cancellation token.</param>
    Task RecordReceiptAsync(
        CrmIdempotencyReceipt receipt,
        CancellationToken ct = default);

    /// <summary>
    /// Increments replay count and updates last replayed timestamp for an existing receipt.
    /// </summary>
    /// <param name="receiptId">Unique identifier of the receipt.</param>
    /// <param name="replayedAtUtc">UTC timestamp of the replay request.</param>
    /// <param name="ct">Cancellation token.</param>
    Task UpdateReplayAsync(
        Guid receiptId,
        DateTime replayedAtUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Clears tracked entity state after a concurrent <c>DbUpdateException</c> so the winning receipt can be queried cleanly.
    /// </summary>
    void DiscardTrackedChangesAfterFailedSave() { }
}
