using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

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

    /// <summary>
    /// Initializes a new instance of <see cref="CapacityBucketAllocator"/>.
    /// </summary>
    public CapacityBucketAllocator(
        IReservationRepository reservationRepository,
        IResourceCapacityBucketRepository bucketRepository,
        ILocalizer localizer
    )
    {
        _reservationRepository = reservationRepository;
        _bucketRepository = bucketRepository;
        _l = localizer;
    }

    /// <summary>
    /// Attempts to atomically reserve capacity buckets for a booking allocation request.
    /// </summary>
    public async Task<Result<CapacityAllocationOutcome>> TryAllocateAsync(
        Guid tenantId,
        ResourceGraph graph,
        IReadOnlyList<CapacityPolicy> policies,
        AvailabilityProjection availability,
        AllocationRequest request,
        CancellationToken ct = default
    )
    {
        // Reads the committed allocations this request competes with and re-runs the pure decision
        // over them. Deliberately a single helper called TWICE per attempt — once to decide, once to
        // confirm after the CAS phase (see the VEN-02 note below) — so the confirming evaluation can
        // never drift from the deciding one.
        async Task<ConflictEvaluation> EvaluateAgainstCommittedStateAsync()
        {
            var active = await _reservationRepository.GetActiveAllocationsOverlappingAsync(
                request.ResourceId,
                request.EffectiveInterval.StartUtc,
                request.EffectiveInterval.EndUtc,
                ct
            );
            var activeAllocations = active
                .Select(r => new ActiveAllocation(
                    r.ResourceId,
                    r.Quantity,
                    new TimeInterval(r.RequestedStartUtc, r.RequestedEndUtc)
                ))
                .ToList();

            return ConflictEvaluator.Evaluate(
                graph,
                policies,
                availability,
                activeAllocations,
                request
            );
        }

        // Undo this attempt's already-applied bucket deltas, newest first, using the exact version
        // each row was left at. We still hold the write lock on every bucket we touched (same open
        // DB transaction, default isolation), so this compensating write cannot itself race.
        async Task RevertAppliedDeltasAsync(
            List<(ResourceBucketKey Key, int PreQuantity, int PostVersion)> applied
        )
        {
            foreach (var (key, preQuantity, postVersion) in Enumerable.Reverse(applied))
            {
                await _bucketRepository.TryApplyDeltaAsync(
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    preQuantity,
                    postVersion,
                    ct
                );
            }
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (attempt > 0)
            {
                var baseDelay = BackoffBaseDelays[
                    Math.Min(attempt - 1, BackoffBaseDelays.Length - 1)
                ];
                var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 15));
                await Task.Delay(baseDelay + jitter, ct);
            }

            // Re-read fresh on every attempt — the whole point of retrying is that a concurrent
            // writer may have changed what "active" means since the last read (D-24).
            var evaluation = await EvaluateAgainstCommittedStateAsync();

            if (!evaluation.IsAllowed)
            {
                // A genuine business rejection is a final, deterministic answer — never retried.
                // Only a stale CAS write (below) causes another attempt.
                return Result.Success(
                    new CapacityAllocationOutcome(evaluation, Array.Empty<ResourceBucketKey>())
                );
            }

            var lockOrder = ConflictEvaluator.DeriveLockOrder(
                graph.AffectedResourceIds,
                request.EffectiveInterval
            );
            var touched = new List<(ResourceBucketKey Key, int PreQuantity, int PostVersion)>();
            var stale = false;

            foreach (var key in lockOrder)
            {
                var bucket = await _bucketRepository.GetOrCreateAsync(
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    ct
                );
                var newQuantity = bucket.ConsumedQuantity + request.Quantity;
                var rows = await _bucketRepository.TryApplyDeltaAsync(
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    newQuantity,
                    bucket.Version,
                    ct
                );

                if (rows == 0)
                {
                    stale = true;
                    break;
                }

                touched.Add((key, bucket.ConsumedQuantity, bucket.Version + 1));
            }

            if (!stale)
            {
                // VEN-02: the CAS above proves no one else moved the versions of the buckets WE
                // locked — it does not prove the decision still holds. The decision's real input is
                // the active-allocation set, and a concurrent transaction can change that without
                // moving any bucket version in `lockOrder`: a reservation mutated outside this
                // allocator (a direct status write), or a contended resource that is not part of
                // this request's lock set. Committing on the strength of the earlier read alone is
                // exactly how a double booking gets written.
                //
                // So confirm the decision against committed state one more time, while we still
                // hold the write lock on every bucket we just wrote. That lock is what makes this
                // check meaningful rather than merely narrowing the window: no other allocator run
                // touching these buckets can commit between this confirmation and ours.
                var confirmed = await EvaluateAgainstCommittedStateAsync();

                if (confirmed.IsAllowed)
                {
                    return Result.Success(
                        new CapacityAllocationOutcome(evaluation, touched.ConvertAll(t => t.Key))
                    );
                }

                // Someone legitimately took the capacity between our decision and our CAS. That is a
                // deterministic business answer, not a lost race, so it is reported rather than
                // retried — retrying would re-read the same committed state, reject again, and
                // convert a precise reason code into a misleading `conflict.row-version`.
                await RevertAppliedDeltasAsync(touched);
                return Result.Success(
                    new CapacityAllocationOutcome(confirmed, Array.Empty<ResourceBucketKey>())
                );
            }

            // This attempt wrote some buckets before hitting a stale one. Revert them now, inside
            // the same still-open transaction, before the next attempt re-reads and re-evaluates —
            // otherwise a retry would stack a second delta on top of an uncommitted-by-design
            // partial write.
            await RevertAppliedDeltasAsync(touched);
        }

        // Retry-safe by construction (D-24: "Never retry silently forever" — 3 attempts, then a
        // definitive, retryable-by-the-CALLER outcome). Nothing was left committed: every attempt
        // either wrote nothing (rejected before the CAS phase) or was fully compensated above.
        return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["booking.capacityRetryExhausted"]);
    }
}
