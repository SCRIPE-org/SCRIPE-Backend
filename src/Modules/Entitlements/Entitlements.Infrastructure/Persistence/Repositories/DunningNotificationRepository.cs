
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IDunningNotificationRepository.
/// </summary>
public class DunningNotificationRepository : IDunningNotificationRepository
{
    private readonly EntitlementsDbContext _db;

    public DunningNotificationRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<bool> ExistsAsync(
        Guid subscriptionId,
        string stage,
        CancellationToken ct = default
    )
    {
        return await _db.DunningNotifications
            .AsNoTracking()
            .AnyAsync(n => n.SubscriptionId == subscriptionId && n.Stage == stage, ct);
    }

    public async Task AddAsync(DunningNotification notification, CancellationToken ct = default)
    {
        await _db.DunningNotifications.AddAsync(notification, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DunningNotification>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        return await _db.DunningNotifications
            .AsNoTracking()
            .Where(n => n.SubscriptionId == subscriptionId)
            .OrderBy(n => n.SentAt)
            .ToListAsync(ct);
    }
}
