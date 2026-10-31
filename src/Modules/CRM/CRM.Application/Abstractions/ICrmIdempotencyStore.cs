using CRM.Domain.Entities;

namespace CRM.Application.Abstractions;

/// <summary>
/// Store for mutating operation idempotency receipts.
/// </summary>
public interface ICrmIdempotencyStore
{
    Task<CrmIdempotencyReceipt?> GetReceiptAsync(
        Guid tenantId,
        string operationKey,
        string idempotencyKeyHash,
        CancellationToken ct = default);

    void AddReceipt(CrmIdempotencyReceipt receipt);

    Task RecordReceiptAsync(
        CrmIdempotencyReceipt receipt,
        CancellationToken ct = default);

    Task UpdateReplayAsync(
        Guid receiptId,
        DateTime replayedAtUtc,
        CancellationToken ct = default);
}
