using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Paymob Event Log Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class PaymobEventLogRepository
    : Repository<PaymobEventLog, Guid>, IPaymobEventLogRepository
{
    public PaymobEventLogRepository(EntitlementsDbContext context)
        : base(context) { }

    public Task<PaymobEventLog?> GetByEventIdAsync(
        string paymobEventId,
        CancellationToken ct = default) =>
        DbSet.FirstOrDefaultAsync(e => e.PaymobEventId == paymobEventId, ct);

    public Task<int> CountByStatusAsync(
        string status,
        CancellationToken ct = default) =>
        DbSet.AsNoTracking().CountAsync(e => e.Status == status, ct);

    public Task<int> CountProcessingOlderThanAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default) =>
        DbSet.AsNoTracking().CountAsync(
            e => e.Status == "Processing" && e.ProcessedAt < cutoffUtc,
            ct);
}
