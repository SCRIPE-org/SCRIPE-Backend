using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>Atomic bucket-side of a confirmed allocation transfer. Source and target keys are
/// acquired as one globally ordered set, which prevents A->B and B->A moves taking locks in an
/// opposing order. The surrounding RSB transaction rolls every applied delta back if the later
/// guarded reservation mutation loses its race.</summary>
public sealed class CapacityTransferCoordinator : ICapacityTransferCoordinator
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromMilliseconds(20),
        TimeSpan.FromMilliseconds(50),
        TimeSpan.FromMilliseconds(100),
    ];

    private readonly IReservationRepository _reservations;
    private readonly IResourceCapacityBucketRepository _buckets;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CapacityTransferCoordinator"/>.
    /// </summary>
    public CapacityTransferCoordinator(
        IReservationRepository reservations,
        IResourceCapacityBucketRepository buckets,
        ILocalizer localizer
    )
    {
        _reservations = reservations;
        _buckets = buckets;
        _l = localizer;
    }

    /// <summary>
    /// Attempts to atomically release source capacity and allocate target capacity for a reservation move.
    /// </summary>
    public async Task<Result<CapacityTransferOutcome>> TryTransferAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource targetResource,
        TimeInterval targetInterval,
        AvailabilityProjection targetAvailability,
        CancellationToken ct = default
    )
    {
        var sourceInterval = new TimeInterval(
            reservation.RequestedStartUtc,
            reservation.RequestedEndUtc
        );
        var sourceKeys = ConflictEvaluator.DeriveLockOrder(
            [reservation.ResourceId],
            sourceInterval
        );
        var targetKeys = ConflictEvaluator.DeriveLockOrder([targetResource.Id], targetInterval);
        var sourceSet = sourceKeys.ToHashSet();
        var targetSet = targetKeys.ToHashSet();
        var lockOrder = sourceSet.Union(targetSet).OrderBy(key => key).ToArray();
        var request = new AllocationRequest(
            targetResource.Id,
            reservation.Quantity,
            targetInterval
        );
        var graph = ResourceGraph.ForLeaf(targetResource.Id);
        var policies = new[] { targetResource.Capacity! };

        async Task<ConflictEvaluation> EvaluateTargetAsync()
        {
            var active = await _reservations.GetActiveAllocationsOverlappingAsync(
                targetResource.Id,
                targetInterval.StartUtc,
                targetInterval.EndUtc,
                reservation.Id,
                ct
            );
            return ConflictEvaluator.Evaluate(
                graph,
                policies,
                targetAvailability,
                active
                    .Select(row => new ActiveAllocation(
                        row.ResourceId,
                        row.Quantity,
                        new TimeInterval(row.RequestedStartUtc, row.RequestedEndUtc)
                    ))
                    .ToList(),
                request
            );
        }

        async Task RevertAsync(List<(ResourceBucketKey Key, int Quantity, int Version)> applied)
        {
            foreach (var item in Enumerable.Reverse(applied))
            {
                await _buckets.TryApplyDeltaAsync(
                    tenantId,
                    item.Key.ResourceId,
                    item.Key.BucketStartUtc,
                    item.Quantity,
                    item.Version,
                    ct
                );
            }
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(
                    Backoff[Math.Min(attempt - 1, Backoff.Length - 1)]
                        + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 15)),
                    ct
                );
            }

            var evaluation = await EvaluateTargetAsync();
            if (!evaluation.IsAllowed)
            {
                return Result.Success(
                    new CapacityTransferOutcome(evaluation, sourceKeys, targetKeys)
                );
            }

            var applied = new List<(ResourceBucketKey Key, int Quantity, int Version)>();
            var stale = false;
            foreach (var key in lockOrder)
            {
                var source = sourceSet.Contains(key);
                var target = targetSet.Contains(key);
                var bucket = source
                    ? await _buckets.GetExistingAsync(
                        tenantId,
                        key.ResourceId,
                        key.BucketStartUtc,
                        ct
                    )
                    : await _buckets.GetOrCreateAsync(
                        tenantId,
                        key.ResourceId,
                        key.BucketStartUtc,
                        ct
                    );

                if (bucket is null || (source && bucket.ConsumedQuantity < reservation.Quantity))
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.capacityReleaseInconsistent"]
                    );
                }

                var newQuantity =
                    bucket.ConsumedQuantity
                    + (target ? reservation.Quantity : 0)
                    - (source ? reservation.Quantity : 0);
                var rows = await _buckets.TryApplyDeltaAsync(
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

                applied.Add((key, bucket.ConsumedQuantity, bucket.Version + 1));
            }

            if (stale)
            {
                await RevertAsync(applied);
                continue;
            }

            var confirmed = await EvaluateTargetAsync();
            if (confirmed.IsAllowed)
            {
                return Result.Success(
                    new CapacityTransferOutcome(confirmed, sourceKeys, targetKeys)
                );
            }

            await RevertAsync(applied);
            return Result.Success(new CapacityTransferOutcome(confirmed, sourceKeys, targetKeys));
        }

        return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["booking.capacityRetryExhausted"]);
    }
}
