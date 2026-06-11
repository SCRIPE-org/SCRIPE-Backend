
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ITrialNotificationRepository.
/// </summary>
public class TrialNotificationRepository : ITrialNotificationRepository
{
    private readonly EntitlementsDbContext _db;

    public TrialNotificationRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<bool> ExistsAsync(
        Guid subscriptionId,
        string stage,
        CancellationToken ct = default
    )
    {
        return await _db.TrialNotifications
            .Where(new TrialNotificationByStageSpec(subscriptionId, stage))
            .AnyAsync(ct);
    }

    public async Task AddAsync(TrialNotification notification, CancellationToken ct = default)
    {
        await _db.TrialNotifications.AddAsync(notification, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TrialNotification>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        return await _db.TrialNotifications
            .Where(new TrialNotificationBySubscriptionSpec(subscriptionId))
            .OrderBy(n => n.SentAt)
            .ToListAsync(ct);
    }
}
