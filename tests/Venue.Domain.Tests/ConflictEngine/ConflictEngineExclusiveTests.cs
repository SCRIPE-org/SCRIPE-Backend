using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>Exclusive (SingleUnit) dimension — Test Matrix §3 items 1, 2, 10, 13, 14.</summary>
public sealed class ConflictEngineExclusiveTests
{
    private readonly Guid _resourceId = Guid.NewGuid();

    [Fact]
    public void Evaluate_Exclusive_AllowsWhenNoActiveAllocations()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeTrue();
        result.ReasonCode.Should().BeNull();
    }

    [Fact]
    public void Evaluate_Exclusive_RejectsOverlappingActiveAllocation()
    {
        // Test Matrix §3, item 1: exclusive overlap rejected.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 30))
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(10, 0), Utc(11, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
    }

    [Fact]
    public void Evaluate_Exclusive_AllowsTouchingIntervals()
    {
        // Test Matrix §3, item 2: [09:00,10:00) and [10:00,11:00) touch but do not overlap.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(10, 0), Utc(11, 0))
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(9, 0), Utc(10, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Exclusive_IgnoresActiveAllocationsForOtherResources()
    {
        var otherResourceId = Guid.NewGuid();
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var active = new[]
        {
            new ActiveAllocation(otherResourceId, 1, new TimeInterval(Utc(9, 0), Utc(10, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Exclusive_RejectsRegardlessOfRequestedQuantity()
    {
        // Exclusive ignores quantity entirely: any overlap is a hard reject, because Exclusive
        // means "any overlap loses", never "shared capacity with a limit of one".
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 30), Utc(10, 30))
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(9, 0), Utc(10, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
    }

    [Fact]
    public void Evaluate_BufferExpansion_CreatesConflictThatRawIntervalsWouldMiss()
    {
        // Test Matrix §3, item 10. Raw request [09:00,10:00) merely touches the existing
        // [10:00,11:00) allocation - but a 30-minute cleanup buffer expands the effective
        // interval to [09:00,10:30), which DOES overlap it.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0)),
            bufferAfter: TimeSpan.FromMinutes(30)
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(10, 0), Utc(11, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
        result.EffectiveInterval.Should().Be(new TimeInterval(Utc(9, 0), Utc(10, 30)));
    }

    [Fact]
    public void Evaluate_BufferExpansion_WithoutABuffer_TouchingRawIntervalsAreStillAllowed()
    {
        // Control case for the test above: with no buffer, the same raw intervals only touch
        // and are correctly allowed.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(10, 0), Utc(11, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Rejection_NamesExclusiveOverlapReasonCode_AndLimitingFactor_NotAGenericString()
    {
        // Test Matrix §3, items 13-14: the result names the limiting factor and the specific
        // failing dimension, never just a boolean or a generic "conflict" string.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 1, new TimeInterval(Utc(9, 0), Utc(10, 0))),
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
        result.EffectiveCapacity.Should().Be(1);
        result.ConsumedQuantity.Should().Be(1);
        result.RequestedQuantity.Should().Be(1);
        result.Explanation.Should().Contain("exclusive");
    }
}
