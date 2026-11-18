using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>Bucket decomposition and lock-order determinism — Test Matrix §3 items 16-18.</summary>
public sealed class ConflictEngineBucketAndLockOrderTests
{
    [Fact]
    public void DecomposeBuckets_SplitsIntervalIntoExpectedThirtyMinuteBuckets()
    {
        // Test Matrix §3, item 17 / Decision Register D-24's own worked example:
        // [09:15,10:45) touches 09:00/09:30/10:00/10:30.
        var interval = new TimeInterval(Utc(9, 15), Utc(10, 45));

        var buckets = ConflictEvaluator.DecomposeBuckets(interval);

        buckets.Should().Equal(Utc(9, 0), Utc(9, 30), Utc(10, 0), Utc(10, 30));
    }

    [Fact]
    public void DecomposeBuckets_ExactlyAlignedOneHourInterval_TouchesExactlyTwoBuckets()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var buckets = ConflictEvaluator.DecomposeBuckets(interval);

        buckets.Should().Equal(Utc(9, 0), Utc(9, 30));
    }

    [Fact]
    public void DecomposeBuckets_SubBucketInterval_TouchesExactlyOneBucket()
    {
        var interval = new TimeInterval(Utc(9, 5), Utc(9, 10));

        var buckets = ConflictEvaluator.DecomposeBuckets(interval);

        buckets.Should().Equal(Utc(9, 0));
    }

    [Fact]
    public void DecomposeBuckets_RespectsACustomBucketSize()
    {
        // The 30-minute default is a recorded, changeable parameter (D-24), not a hardcoded
        // assumption - proven here by actually changing it.
        var interval = new TimeInterval(Utc(9, 5), Utc(9, 40));

        var buckets = ConflictEvaluator.DecomposeBuckets(interval, TimeSpan.FromMinutes(15));

        buckets.Should().Equal(Utc(9, 0), Utc(9, 15), Utc(9, 30));
    }

    [Fact]
    public void DecomposeBuckets_RejectsNonPositiveBucketSize()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var act = () => ConflictEvaluator.DecomposeBuckets(interval, TimeSpan.Zero);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void DeriveLockOrder_SortsByResourceIdThenByBucketStart()
    {
        var idA = Guid.NewGuid();
        var idB = Guid.NewGuid();
        var (lower, higher) = idA.CompareTo(idB) <= 0 ? (idA, idB) : (idB, idA);
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0)); // 2 buckets: 09:00, 09:30

        var order = ConflictEvaluator.DeriveLockOrder(new[] { higher, lower }, interval);

        order
            .Should()
            .Equal(
                new ResourceBucketKey(lower, Utc(9, 0)),
                new ResourceBucketKey(lower, Utc(9, 30)),
                new ResourceBucketKey(higher, Utc(9, 0)),
                new ResourceBucketKey(higher, Utc(9, 30))
            );
    }

    [Fact]
    public void DeriveLockOrder_IsStableAcrossInputPermutations()
    {
        // Test Matrix §3, item 16: deterministic lock order is stable for any input permutation.
        // Every participant in a composite/partition graph must compute the identical order
        // regardless of which order they happened to enumerate the affected resources in.
        var ids = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        var interval = new TimeInterval(Utc(9, 15), Utc(10, 45));

        var baseline = ConflictEvaluator.DeriveLockOrder(ids, interval);

        var permutations = new[]
        {
            ids.OrderBy(_ => Guid.NewGuid()).ToList(),
            Enumerable.Reverse(ids).ToList(),
            ids.OrderBy(_ => Guid.NewGuid()).ToList(),
        };

        foreach (var permutation in permutations)
        {
            var result = ConflictEvaluator.DeriveLockOrder(permutation, interval);
            result.Should().Equal(baseline.ToArray());
        }
    }

    [Fact]
    public void Evaluate_OverlapCorrectness_UsesExactIntervals_NotBucketEquality()
    {
        // Test Matrix §3, item 18 (Decision Register D-18): two intervals can share a
        // 30-minute bucket and still not overlap - overlap correctness must never be a
        // bucket-equality shortcut.
        var resourceId = Guid.NewGuid();
        var existingInterval = new TimeInterval(Utc(9, 0), Utc(9, 10));
        var requestInterval = new TimeInterval(Utc(9, 20), Utc(9, 30));

        // Sanity check: they really do share a bucket, yet do not overlap exactly.
        var existingBuckets = ConflictEvaluator.DecomposeBuckets(existingInterval);
        var requestBuckets = ConflictEvaluator.DecomposeBuckets(requestInterval);
        existingBuckets
            .Intersect(requestBuckets)
            .Should()
            .NotBeEmpty(
                "the two intervals must share at least one bucket for this test to be meaningful"
            );
        existingInterval.Overlaps(requestInterval).Should().BeFalse();

        var request = new AllocationRequest(resourceId, 1, requestInterval);
        var active = new[] { new ActiveAllocation(resourceId, 1, existingInterval) };
        var graph = ResourceGraph.ForLeaf(resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
    }
}
