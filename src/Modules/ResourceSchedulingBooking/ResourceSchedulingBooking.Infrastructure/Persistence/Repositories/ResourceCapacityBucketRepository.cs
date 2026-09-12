using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.ResourceCapacityBucket;

/// <summary>
/// ResourceCapacityBucket repository implementation — the D-24 compare-and-swap accessor.
/// </summary>
public class ResourceCapacityBucketRepository : Repository<Entity, Guid>, IResourceCapacityBucketRepository
{
    public ResourceCapacityBucketRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<Entity?> GetExistingAsync(
        Guid tenantId, Guid resourceId, DateTime bucketStartUtc, CancellationToken ct = default) =>
        await AsNoTracking().FirstOrDefaultAsync(
            b =>
                b.TenantId == tenantId &&
                b.ResourceId == resourceId &&
                b.BucketStartUtc == bucketStartUtc,
            ct);

    public async Task<Entity> GetOrCreateAsync(
        Guid tenantId, Guid resourceId, DateTime bucketStartUtc, CancellationToken ct = default)
    {
        var existing = await AsNoTracking().FirstOrDefaultAsync(
            b => b.TenantId == tenantId && b.ResourceId == resourceId && b.BucketStartUtc == bucketStartUtc, ct);
        if (existing is not null)
        {
            return existing;
        }

        var created = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceId = resourceId,
            BucketStartUtc = bucketStartUtc,
            ConsumedQuantity = 0,
            Version = 0,
            UpdatedAtUtc = DateTime.UtcNow,
        };

        // First-use creation. Immediate insert (not deferred to the caller's later
        // SaveChangesAsync) so a subsequent TryApplyDeltaAsync in the SAME attempt can find the
        // row via ExecuteUpdateAsync, which bypasses the change tracker entirely.
        //
        // Known limitation (documented, not fixed here): two concurrent transactions creating the
        // SAME brand-new bucket for the first time race on the unique (TenantId, ResourceId,
        // BucketStartUtc) index; the loser's SaveChangesAsync throws DbUpdateException. This
        // narrow first-use-only race is not caught/retried here because safely doing so is
        // provider-specific (a failed statement aborts the whole transaction on PostgreSQL until
        // rollback, but not on SQL Server/Oracle) and cannot be validated without a live database
        // in this Docker-less environment (D-06) — true concurrency behaviour is explicitly
        // DEFERRED ENVIRONMENT VALIDATION. Once a bucket exists (the overwhelmingly common case
        // after the very first booking against a resource/time-slot), this method never writes.
        Context.Add(created);
        await Context.SaveChangesAsync(ct);
        Context.Entry(created).State = EntityState.Detached;
        return created;
    }

    public async Task<int> TryApplyDeltaAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default) =>
        await DbSet
            .Where(b =>
                b.TenantId == tenantId &&
                b.ResourceId == resourceId &&
                b.BucketStartUtc == bucketStartUtc &&
                b.Version == observedVersion)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.ConsumedQuantity, newConsumedQuantity)
                .SetProperty(b => b.Version, b => b.Version + 1)
                .SetProperty(b => b.UpdatedAtUtc, DateTime.UtcNow), ct);

    // IgnoreQueryFilters below: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors above would silently see nothing for a real tenant — R-04
    // / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).

    public async Task<Entity?> GetExistingIgnoreFiltersAsync(
        Guid tenantId, Guid resourceId, DateTime bucketStartUtc, CancellationToken ct = default) =>
        await AsNoTrackingIgnoreFilters()
            .FirstOrDefaultAsync(b =>
                b.TenantId == tenantId && b.ResourceId == resourceId && b.BucketStartUtc == bucketStartUtc, ct);

    public async Task<int> TryApplyDeltaIgnoreFiltersAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default) =>
        await AsQueryableIgnoreFilters()
            .Where(b =>
                b.TenantId == tenantId &&
                b.ResourceId == resourceId &&
                b.BucketStartUtc == bucketStartUtc &&
                b.Version == observedVersion)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.ConsumedQuantity, newConsumedQuantity)
                .SetProperty(b => b.Version, b => b.Version + 1)
                .SetProperty(b => b.UpdatedAtUtc, DateTime.UtcNow), ct);
}
