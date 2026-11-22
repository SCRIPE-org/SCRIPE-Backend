using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Services;

/// <summary>
/// Unit tests for the D-24 compare-and-swap retry loop, isolated from the rest of
/// CreateHoldCommand's orchestration. Every test uses <see cref="ResourceAllocationMode.PooledUnits"/>
/// with a generous limit so <c>ConflictEvaluator.Evaluate</c> always says "allowed" here —
/// exclusive-overlap/shared-capacity rejection is the pure engine's own, already-tested concern
/// (Venue.Domain.Tests); these tests exercise only the retry/compensation
/// mechanics this class owns, per the work-package instruction that mocking the repository to
/// simulate stale versions is legitimate for testing this OWN retry-loop logic.
/// </summary>
public sealed class CapacityBucketAllocatorTests
{
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly IResourceCapacityBucketRepository _bucketRepository =
        Substitute.For<IResourceCapacityBucketRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CapacityBucketAllocator _allocator;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public CapacityBucketAllocatorTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _reservationRepository
            .GetActiveAllocationsOverlappingAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Reservation>());

        _allocator = new CapacityBucketAllocator(_reservationRepository, _bucketRepository, _l);
    }

    private static DateTime Utc(int hour, int minute) =>
        new(2026, 1, 1, hour, minute, 0, DateTimeKind.Utc);

    private static CapacityPolicy GenerousSharedCapacity() =>
        new()
        {
            AllocationMode = ResourceAllocationMode.PooledUnits,
            MaxConcurrentUsage = 100,
            OverbookingAllowed = false,
        };

    private AllocationRequest OneHourRequest() =>
        new(_resourceId, 1, new TimeInterval(Utc(9, 0), Utc(10, 0)));

    private AvailabilityProjection OpenForWholeRequest(AllocationRequest request) =>
        new(_resourceId, new[] { request.EffectiveInterval });

    private ResourceGraph Graph() => ResourceGraph.ForLeaf(_resourceId);

    private IReadOnlyList<CapacityPolicy> Policies() => new[] { GenerousSharedCapacity() };

    [Fact]
    public async Task TryAllocateAsync_ShouldSucceedOnFirstAttempt_WhenNoContention()
    {
        var request = OneHourRequest();
        _bucketRepository
            .GetOrCreateAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo => new ResourceCapacityBucket
            {
                ResourceId = _resourceId,
                BucketStartUtc = callInfo.ArgAt<DateTime>(2),
                ConsumedQuantity = 0,
                Version = 0,
            });
        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Evaluation.IsAllowed.Should().BeTrue();
        // [09:00,10:00) touches exactly the 09:00 and 09:30 buckets.
        result.Value.TouchedBuckets.Should().HaveCount(2);
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldReturnRejected_WithoutTouchingAnyBucket_WhenConflictEvaluatorRejects()
    {
        var request = OneHourRequest();
        // Force ConflictEvaluator to reject: an existing allocation that already fills the pool.
        _reservationRepository
            .GetActiveAllocationsOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<Reservation>
                {
                    new()
                    {
                        ResourceId = _resourceId,
                        Quantity = 100,
                        RequestedStartUtc = Utc(9, 0),
                        RequestedEndUtc = Utc(10, 0),
                    },
                }
            );

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                "a definitive business rejection is a successful evaluation, not an infrastructure failure"
            );
        result.Value.Evaluation.IsAllowed.Should().BeFalse();
        result.Value.Evaluation.ReasonCode.Should().Be(ConflictReasonCode.SharedCapacityExceeded);
        result.Value.TouchedBuckets.Should().BeEmpty();
        await _bucketRepository
            .DidNotReceive()
            .GetOrCreateAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldRetry_WhenFirstAttemptGoesStale_ThenSucceed()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(9, 30))
        ); // single bucket
        var callCount = 0;
        _bucketRepository
            .GetOrCreateAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo => new ResourceCapacityBucket
            {
                ResourceId = _resourceId,
                BucketStartUtc = callInfo.ArgAt<DateTime>(2),
                ConsumedQuantity = 0,
                Version = 0,
            });
        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                callCount++;
                return callCount == 1 ? 0 : 1; // stale on the very first CAS attempt, succeeds on retry
            });

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Evaluation.IsAllowed.Should().BeTrue();
        callCount.Should().Be(2);
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldExhaustAfterThreeAttempts_AndReturnConcurrencyConflict()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(9, 30))
        );
        _bucketRepository
            .GetOrCreateAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo => new ResourceCapacityBucket
            {
                ResourceId = _resourceId,
                BucketStartUtc = callInfo.ArgAt<DateTime>(2),
                ConsumedQuantity = 0,
                Version = 0,
            });
        // Always stale — every attempt loses the race.
        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        // 3 attempts, 1 bucket, 1 TryApplyDeltaAsync call per attempt (no revert needed — nothing
        // ever succeeded to compensate).
        await _bucketRepository
            .Received(3)
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// A 2-bucket request where the SECOND bucket's CAS goes stale exactly once. The allocator
    /// must revert the FIRST bucket's already-applied delta before retrying — otherwise the
    /// eventual successful retry would apply a second delta on top of the uncompensated one,
    /// double-counting consumed capacity that only one real allocation justifies.
    /// </summary>
    [Fact]
    public async Task TryAllocateAsync_ShouldCompensateEarlierBucketWrites_WhenALaterBucketGoesStale_ThenSucceedWithoutDoubleCounting()
    {
        var request = OneHourRequest(); // touches 09:00 and 09:30
        var secondBucketStart = Utc(9, 30);
        var state = new Dictionary<DateTime, (int ConsumedQuantity, int Version)>();
        var secondBucketAttempts = 0;

        _bucketRepository
            .GetOrCreateAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var bucketStart = callInfo.ArgAt<DateTime>(2);
                var (consumed, version) = state.TryGetValue(bucketStart, out var existing)
                    ? existing
                    : (0, 0);
                return new ResourceCapacityBucket
                {
                    ResourceId = _resourceId,
                    BucketStartUtc = bucketStart,
                    ConsumedQuantity = consumed,
                    Version = version,
                };
            });

        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var bucketStart = callInfo.ArgAt<DateTime>(2);
                var newQuantity = callInfo.ArgAt<int>(3);
                var observedVersion = callInfo.ArgAt<int>(4);
                var (_, currentVersion) = state.TryGetValue(bucketStart, out var existing)
                    ? existing
                    : (0, 0);

                if (currentVersion != observedVersion)
                {
                    return 0;
                }

                if (bucketStart == secondBucketStart)
                {
                    secondBucketAttempts++;
                    if (secondBucketAttempts == 1)
                    {
                        return 0; // stale exactly once, forcing the allocator to compensate + retry
                    }
                }

                state[bucketStart] = (newQuantity, currentVersion + 1);
                return 1;
            });

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Evaluation.IsAllowed.Should().BeTrue();
        // Exactly one allocation's worth of quantity per bucket — not two — proves the
        // first bucket's write from the failed attempt was correctly reverted before the retry.
        state[Utc(9, 0)].ConsumedQuantity.Should().Be(1);
        state[secondBucketStart].ConsumedQuantity.Should().Be(1);
    }

    // ── VEN-02 regression suite ────────────────────────────────────────────
    //
    // The defect: the allocation DECISION is made by ConflictEvaluator.Evaluate from the active
    // allocations read at the top of the attempt, but the compare-and-swap that follows guards only
    // each bucket's own Version. Same-bucket contention is already handled correctly (the CAS
    // returns 0 rows and the loop re-reads AND re-evaluates), so these tests deliberately let every
    // CAS SUCCEED and instead change the decision inputs underneath it — a concurrent commit that
    // never touches a bucket version in `lockOrder`: a reservation mutated outside the allocator
    // (BookingHoldExpiryJob, a direct status write), or a resource outside the locked set.
    //
    // Before the fix these all committed an allocation the evaluator would have refused.

    /// <summary>Bucket state shared by the VEN-02 tests: a fake row store keyed by bucket start,
    /// honouring the real CAS contract (write only when the observed version still matches).</summary>
    private Dictionary<DateTime, (int ConsumedQuantity, int Version)> WireBucketStore()
    {
        var state = new Dictionary<DateTime, (int ConsumedQuantity, int Version)>();

        _bucketRepository
            .GetOrCreateAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var bucketStart = callInfo.ArgAt<DateTime>(2);
                var (consumed, version) = state.TryGetValue(bucketStart, out var existing)
                    ? existing
                    : (0, 0);
                return new ResourceCapacityBucket
                {
                    ResourceId = _resourceId,
                    BucketStartUtc = bucketStart,
                    ConsumedQuantity = consumed,
                    Version = version,
                };
            });

        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var bucketStart = callInfo.ArgAt<DateTime>(2);
                var newQuantity = callInfo.ArgAt<int>(3);
                var observedVersion = callInfo.ArgAt<int>(4);
                var (_, currentVersion) = state.TryGetValue(bucketStart, out var existing)
                    ? existing
                    : (0, 0);

                if (currentVersion != observedVersion)
                {
                    return 0;
                }

                state[bucketStart] = (newQuantity, currentVersion + 1);
                return 1;
            });

        return state;
    }

    /// <summary>
    /// Returns an empty active set on the first read and <paramref name="afterwards"/> on every
    /// later read — a competitor that committed after our decision was taken but whose write did
    /// not move any bucket version we are CAS-ing on.
    /// </summary>
    private void WireConcurrentCommitAfterFirstRead(List<Reservation> afterwards)
    {
        var reads = 0;
        _reservationRepository
            .GetActiveAllocationsOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<IReadOnlyList<Reservation>>(_ =>
            {
                reads++;
                return reads == 1 ? new List<Reservation>() : afterwards;
            });
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldRejectSharedCapacity_WhenAConcurrentCommitFillsThePoolAfterTheDecision()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(9, 30))
        );
        var state = WireBucketStore();
        WireConcurrentCommitAfterFirstRead(
            new List<Reservation>
            {
                new()
                {
                    ResourceId = _resourceId,
                    Quantity = 100, // fills GenerousSharedCapacity's MaxConcurrentUsage exactly
                    RequestedStartUtc = Utc(9, 0),
                    RequestedEndUtc = Utc(9, 30),
                },
            }
        );

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                "a re-validated business rejection is a deterministic answer, not an infrastructure fault"
            );
        result
            .Value.Evaluation.IsAllowed.Should()
            .BeFalse(
                "the pool was full by the time the CAS committed, so this allocation must not stand"
            );
        result.Value.Evaluation.ReasonCode.Should().Be(ConflictReasonCode.SharedCapacityExceeded);
        result.Value.TouchedBuckets.Should().BeEmpty("a rejected allocation owns no buckets");
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldRejectExclusive_WhenAConcurrentHoldTakesTheSlotAfterTheDecision()
    {
        var exclusive = new[]
        {
            new CapacityPolicy
            {
                AllocationMode = ResourceAllocationMode.SingleUnit,
                MaxConcurrentUsage = 1,
                OverbookingAllowed = false,
            },
        };
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(9, 30))
        );
        WireBucketStore();
        WireConcurrentCommitAfterFirstRead(
            new List<Reservation>
            {
                new()
                {
                    ResourceId = _resourceId,
                    Quantity = 1,
                    RequestedStartUtc = Utc(9, 0),
                    RequestedEndUtc = Utc(9, 30),
                },
            }
        );

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            exclusive,
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Evaluation.IsAllowed.Should()
            .BeFalse("this is the double-booking case the whole module exists to prevent");
        result.Value.Evaluation.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
        result.Value.TouchedBuckets.Should().BeEmpty();
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldRevertEveryBucketItWrote_WhenTheDecisionIsInvalidatedAfterTheCas()
    {
        var request = OneHourRequest(); // touches the 09:00 and 09:30 buckets
        var state = WireBucketStore();
        WireConcurrentCommitAfterFirstRead(
            new List<Reservation>
            {
                new()
                {
                    ResourceId = _resourceId,
                    Quantity = 100,
                    RequestedStartUtc = Utc(9, 0),
                    RequestedEndUtc = Utc(10, 0),
                },
            }
        );

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.Value.Evaluation.IsAllowed.Should().BeFalse();
        // The CAS had already applied +1 to both buckets before re-validation refused the
        // allocation. Leaving those deltas behind would permanently consume capacity that no
        // reservation justifies, and would starve the resource one phantom unit at a time.
        state[Utc(9, 0)]
            .ConsumedQuantity.Should()
            .Be(0, "the 09:00 bucket's delta must be compensated");
        state[Utc(9, 30)]
            .ConsumedQuantity.Should()
            .Be(0, "the 09:30 bucket's delta must be compensated");
    }

    [Fact]
    public async Task TryAllocateAsync_ShouldRevalidateTheDecisionAfterTheCas_OnTheSuccessPath()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(9, 30))
        );
        var state = WireBucketStore();
        // Active set never changes — the allocation is genuinely safe and must still commit.

        var result = await _allocator.TryAllocateAsync(
            _tenantId,
            Graph(),
            Policies(),
            OpenForWholeRequest(request),
            request,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Evaluation.IsAllowed.Should()
            .BeTrue("nothing changed underneath a valid allocation");
        result.Value.TouchedBuckets.Should().HaveCount(1);
        state[Utc(9, 0)].ConsumedQuantity.Should().Be(1);

        // Pins the fix itself: the decision is read once to decide and once to confirm, so a
        // concurrent commit in between cannot survive. Without the second read this whole suite
        // is vacuous.
        await _reservationRepository
            .Received(2)
            .GetActiveAllocationsOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }
}
