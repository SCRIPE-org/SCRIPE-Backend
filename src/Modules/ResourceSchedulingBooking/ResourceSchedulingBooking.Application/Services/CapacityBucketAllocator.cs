using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.ConflictEngine;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Services;

/// <summary>
/// Default <see cref="ICapacityBucketAllocator"/> — the D-24 compare-and-swap retry loop around
/// the sibling work package's pure <c>ConflictEvaluator.Evaluate</c>.
/// </summary>
public sealed class CapacityBucketAllocator : ICapacityBucketAllocator
{
    private const int MaxAttempts = 3;

    /// <summary>Base backoff before attempts 2 and 3 (D-24: "roughly 20/50/100 ms"); jitter is added on top.</summary>
    private static readonly TimeSpan[] BackoffBaseDelays =
    {
        TimeSpan.FromMilliseconds(20),
        TimeSpan.FromMilliseconds(50),
        TimeSpan.FromMilliseconds(100),
    };

    private readonly IReservationRepository _reservationRepository;
    private readonly IResourceCapacityBucketRepository _bucketRepository;
    private readonly ILocalizer _l;

    public CapacityBucketAllocator(
        IReservationRepository reservationRepository,
        IResourceCapacityBucketRepository bucketRepository,
        ILocalizer localizer)
    {
        _reservationRepository = reservationRepository;
        _bucketRepository = bucketRepository;
        _l = localizer;
    }

    public async Task<Result<CapacityAllocationOutcome>> TryAllocateAsync(
        Guid tenantId,
        ResourceGraph graph,
        IReadOnlyList<CapacityPolicy> policies,
        AvailabilityProjection availability,
        AllocationRequest request,
        CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (attempt > 0)
            {
                var baseDelay = BackoffBaseDelays[Math.Min(attempt - 1, BackoffBaseDelays.Length - 1)];
                var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 15));
                await Task.Delay(baseDelay + jitter, ct);
            }

            // Re-read fresh on every attempt — the whole point of retrying is that a concurrent
            // writer may have changed what "active" means since the last read (D-24).
            var active = await _reservationRepository.GetActiveAllocationsOverlappingAsync(
                request.ResourceId, request.EffectiveInterval.StartUtc, request.EffectiveInterval.EndUtc, ct);
            var activeAllocations = active
                .Select(r => new ActiveAllocation(r.ResourceId, r.Quantity, new TimeInterval(r.RequestedStartUtc, r.RequestedEndUtc)))
                .ToList();

            var evaluation = ConflictEvaluator.Evaluate(graph, policies, availability, activeAllocations, request);

            if (!evaluation.IsAllowed)
            {
                // A genuine business rejection is a final, deterministic answer — never retried.
                // Only a stale CAS write (below) causes another attempt.
                return Result.Success(new CapacityAllocationOutcome(evaluation, Array.Empty<ResourceBucketKey>()));
            }

            var lockOrder = ConflictEvaluator.DeriveLockOrder(graph.AffectedResourceIds, request.EffectiveInterval);
            var touched = new List<(ResourceBucketKey Key, int PreQuantity, int PostVersion)>();
            var stale = false;

            foreach (var key in lockOrder)
            {
                var bucket = await _bucketRepository.GetOrCreateAsync(tenantId, key.ResourceId, key.BucketStartUtc, ct);
                var newQuantity = bucket.ConsumedQuantity + request.Quantity;
                var rows = await _bucketRepository.TryApplyDeltaAsync(
                    tenantId, key.ResourceId, key.BucketStartUtc, newQuantity, bucket.Version, ct);

                if (rows == 0)
                {
                    stale = true;
                    break;
                }

                touched.Add((key, bucket.ConsumedQuantity, bucket.Version + 1));
            }

            if (!stale)
            {
                return Result.Success(new CapacityAllocationOutcome(
                    evaluation, touched.ConvertAll(t => t.Key)));
            }

            // This attempt wrote some buckets before hitting a stale one. Revert them now, inside
            // the same still-open transaction, before the next attempt re-reads and re-evaluates —
            // otherwise a retry would stack a second delta on top of an uncommitted-by-design
            // partial write. We still hold the write lock on every bucket we just touched (same
            // open DB transaction, default isolation), so this compensating write cannot itself
            // race with another transaction — it uses the exact version we just left the row at.
            foreach (var (key, preQuantity, postVersion) in Enumerable.Reverse(touched))
            {
                await _bucketRepository.TryApplyDeltaAsync(
                    tenantId, key.ResourceId, key.BucketStartUtc, preQuantity, postVersion, ct);
            }
        }

        // Retry-safe by construction (D-24: "Never retry silently forever" — 3 attempts, then a
        // definitive, retryable-by-the-CALLER outcome). Nothing was left committed: every attempt
        // either wrote nothing (rejected before the CAS phase) or was fully compensated above.
        return Error.Conflict(
            ErrorCodes.ConcurrencyConflict,
            _l["booking.capacityRetryExhausted"]);
    }
}
