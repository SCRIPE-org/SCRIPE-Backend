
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
    public TrialSnapshotRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<TrialSnapshot?> GetBySubscriptionIdAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new TrialSnapshotBySubscriptionSpec(subscriptionId))
            .FirstOrDefaultAsync(ct);
    }
}
