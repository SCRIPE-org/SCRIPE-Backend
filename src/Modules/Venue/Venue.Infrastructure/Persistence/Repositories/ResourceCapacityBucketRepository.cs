using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.ResourceCapacityBucket;

/// <summary>
/// ResourceCapacityBucket repository implementation — the D-24 compare-and-swap accessor.
/// </summary>
public class ResourceCapacityBucketRepository
    : Repository<Entity, Guid>,
        IResourceCapacityBucketRepository
{
    /// <summary>Initializes a new instance of the <see cref="ResourceCapacityBucketRepository"/> class.</summary>
    public ResourceCapacityBucketRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<Entity?> GetExistingAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                b =>
                    b.TenantId == tenantId
                    && b.ResourceId == resourceId
                    && b.BucketStartUtc == bucketStartUtc,
                ct
            );

    /// <inheritdoc />
    public async Task<Entity> GetOrCreateAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    )
    {
        var existing = await AsNoTracking()
            .FirstOrDefaultAsync(
                b =>
                    b.TenantId == tenantId
                    && b.ResourceId == resourceId
                    && b.BucketStartUtc == bucketStartUtc,
                ct
            );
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
        // A first-use race is arbitrated by the unique (TenantId, ResourceId, BucketStartUtc)
        // index. If the insert loses, recovery below is allowed only when EF's transaction
        // savepoint can isolate the failed SaveChanges and the committed row with this exact key
        // is visible. Other failures and providers/transactions without savepoint support remain
        // failures; callers can retry using their existing business-intent key.
        Context.Add(created);
        try
        {
            await Context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException saveException)
        {
            // EF Core rolls a failed SaveChanges back to its transaction savepoint when the
            // provider supports savepoints. Without that guarantee, the caller's transaction may
            // be unusable (notably PostgreSQL), so leave the original failure visible.
            var transaction = Context.Database.CurrentTransaction;
            if (transaction is not null && !transaction.SupportsSavepoints)
                throw;

            // Only recover when this insert was among the failed entries and another context
            // committed the same natural bucket key. This stays provider-neutral: the unique
            // index arbitrates the race, and the exact persisted key proves the winner.
            var failedBucketInsert = saveException.Entries.Any(entry =>
                ReferenceEquals(entry.Entity, created)
            );
            if (!failedBucketInsert)
                throw;

            Context.Entry(created).State = EntityState.Detached;
            var winner = await AsNoTracking()
                .FirstOrDefaultAsync(
                    b =>
                        b.TenantId == tenantId
                        && b.ResourceId == resourceId
                        && b.BucketStartUtc == bucketStartUtc,
                    ct
                );
            if (winner is null || winner.Id == created.Id)
                throw;

            return winner;
        }

        Context.Entry(created).State = EntityState.Detached;
        return created;
    }

    /// <inheritdoc />
    public async Task<int> TryApplyDeltaAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(b =>
                b.TenantId == tenantId
                && b.ResourceId == resourceId
                && b.BucketStartUtc == bucketStartUtc
                && b.Version == observedVersion
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(b => b.ConsumedQuantity, newConsumedQuantity)
                        .SetProperty(b => b.Version, b => b.Version + 1)
                        .SetProperty(b => b.UpdatedAtUtc, DateTime.UtcNow),
                ct
            );

    // IgnoreQueryFilters below: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors above would silently see nothing for a real tenant — R-04
    // / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).

    /// <inheritdoc />
    public async Task<Entity?> GetExistingIgnoreFiltersAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .FirstOrDefaultAsync(
                b =>
                    b.TenantId == tenantId
                    && b.ResourceId == resourceId
                    && b.BucketStartUtc == bucketStartUtc,
                ct
            );

    /// <inheritdoc />
    public async Task<int> TryApplyDeltaIgnoreFiltersAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime bucketStartUtc,
        int newConsumedQuantity,
        int observedVersion,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(b =>
                b.TenantId == tenantId
                && b.ResourceId == resourceId
                && b.BucketStartUtc == bucketStartUtc
                && b.Version == observedVersion
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(b => b.ConsumedQuantity, newConsumedQuantity)
                        .SetProperty(b => b.Version, b => b.Version + 1)
                        .SetProperty(b => b.UpdatedAtUtc, DateTime.UtcNow),
                ct
            );
}
