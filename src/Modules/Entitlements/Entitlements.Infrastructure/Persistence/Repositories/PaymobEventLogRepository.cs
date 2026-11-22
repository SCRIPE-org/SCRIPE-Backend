using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Paymob Event Log Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class PaymobEventLogRepository
    : Repository<PaymobEventLog, Guid>,
        IPaymobEventLogRepository
{
    public PaymobEventLogRepository(EntitlementsDbContext context)
        : base(context) { }

    public Task<PaymobEventLog?> GetByEventIdAsync(
        string paymobEventId,
        CancellationToken ct = default
    ) => DbSet.FirstOrDefaultAsync(e => e.PaymobEventId == paymobEventId, ct);

    public async Task<bool> TryClaimForRetryAsync(
        string paymobEventId,
        DateTime staleProcessingCutoffUtc,
        string safeMetadataJson,
        DateTime claimedAtUtc,
        CancellationToken ct = default
    )
    {
        var affected = await DbSet
            .Where(e =>
                e.PaymobEventId == paymobEventId
                && (
                    e.Status == "Failed"
                    || e.Status == "RecoveryPending"
                    || (e.Status == "Processing" && e.ProcessedAt < staleProcessingCutoffUtc)
                )
            )
            .ExecuteUpdateAsync(
                update =>
                    update
                        .SetProperty(e => e.Status, "Processing")
                        .SetProperty(e => e.ErrorMessage, (string?)null)
                        .SetProperty(e => e.SafeMetadataJson, safeMetadataJson)
                        .SetProperty(
                            e => e.AttemptCount,
                            e => e.AttemptCount < 1 ? 2 : e.AttemptCount + 1
                        )
                        .SetProperty(e => e.ProcessedAt, claimedAtUtc)
                        .SetProperty(e => e.ModifiedAt, claimedAtUtc),
                ct
            );

        return affected == 1;
    }

    public Task<int> CountByStatusAsync(string status, CancellationToken ct = default) =>
        DbSet.AsNoTracking().CountAsync(e => e.Status == status, ct);

    public Task<int> CountProcessingOlderThanAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    ) =>
        DbSet
            .AsNoTracking()
            .CountAsync(e => e.Status == "Processing" && e.ProcessedAt < cutoffUtc, ct);
}
