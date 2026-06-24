using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Stripe Event Log Repository component within the identity, billing, or system layers.
/// </summary>
public class StripeEventLogRepository
    : Repository<StripeEventLog, Guid>, IStripeEventLogRepository
{
    public StripeEventLogRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<bool> ExistsAsync(
        string stripeEventId,
        CancellationToken ct = default)
    {
        return await DbSet
            .AnyAsync(e => e.StripeEventId == stripeEventId, ct);
    }

    public async Task<StripeEventLog?> GetByEventIdAsync(
        string stripeEventId,
        CancellationToken ct = default)
    {
        return await DbSet
            .FirstOrDefaultAsync(e => e.StripeEventId == stripeEventId, ct);
    }

    public async Task<int> CountByStatusAsync(
        string status,
        CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .CountAsync(e => e.Status == status, ct);
    }

    public async Task<int> CountProcessingOlderThanAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .CountAsync(
                e => e.Status == "Processing" &&
                     e.ProcessedAt < cutoffUtc,
                ct);
    }
}
