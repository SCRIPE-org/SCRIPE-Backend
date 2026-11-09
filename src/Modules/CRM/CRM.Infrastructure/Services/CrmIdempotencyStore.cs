using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// EF Core persistence implementation of the CRM idempotency store.
/// Enforces exactly-once execution for mutating CRM operations.
/// </summary>
public sealed class CrmIdempotencyStore(CRMDbContext dbContext) : ICrmIdempotencyStore
{
    private readonly CRMDbContext _dbContext = dbContext;

    public async Task<CrmIdempotencyReceipt?> GetReceiptAsync(
        Guid tenantId,
        string operationKey,
        string idempotencyKeyHash,
        CancellationToken ct = default
    )
    {
        var utcNow = DateTime.UtcNow;
        return await _dbContext
            .IdempotencyReceipts.Where(r =>
                r.TenantId == tenantId
                && !r.IsDeleted
                && r.OperationKey == operationKey
                && r.IdempotencyKeyHash == idempotencyKeyHash
                && r.ExpiresAtUtc > utcNow
            )
            .FirstOrDefaultAsync(ct);
    }

    public void AddReceipt(CrmIdempotencyReceipt receipt)
    {
        _dbContext.IdempotencyReceipts.Add(receipt);
    }

    public async Task RecordReceiptAsync(
        CrmIdempotencyReceipt receipt,
        CancellationToken ct = default
    )
    {
        _dbContext.IdempotencyReceipts.Add(receipt);
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task UpdateReplayAsync(
        Guid receiptId,
        DateTime replayedAtUtc,
        CancellationToken ct = default
    )
    {
        var receipt = await _dbContext.IdempotencyReceipts.FindAsync([receiptId], ct);
        if (receipt is not null)
        {
            receipt.ReplayCount++;
            receipt.LastReplayedAtUtc = replayedAtUtc;
            await _dbContext.SaveChangesAsync(ct);
        }
    }

    public void DiscardTrackedChangesAfterFailedSave()
    {
        _dbContext.ChangeTracker.Clear();
    }
}
