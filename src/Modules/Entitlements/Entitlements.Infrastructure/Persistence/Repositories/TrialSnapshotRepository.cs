using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Trial snapshot repository implementation.
/// </summary>
public class TrialSnapshotRepository : Repository<TrialSnapshot, Guid>, ITrialSnapshotRepository
{
    private readonly IRlsElevationScope? _rlsElevation;

    public TrialSnapshotRepository(
        EntitlementsDbContext context,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _rlsElevation = rlsElevation;
    }

    public async Task<TrialSnapshot?> GetBySubscriptionIdAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        var query = _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
            ? AsNoTrackingIgnoreFilters()
            : AsNoTracking();

        return await query
            .Where(new TrialSnapshotBySubscriptionSpec(subscriptionId))
            .FirstOrDefaultAsync(ct);
    }
}
