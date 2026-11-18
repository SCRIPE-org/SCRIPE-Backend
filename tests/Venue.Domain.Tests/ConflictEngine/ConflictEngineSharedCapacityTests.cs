using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>SharedCapacity (PooledUnits) dimension — Test Matrix §3 item 3, plus 13/14.</summary>
public sealed class ConflictEngineSharedCapacityTests
{
    private readonly Guid _resourceId = Guid.NewGuid();

    private static ActiveAllocation[] Allocations(
        Guid resourceId,
        TimeInterval interval,
        params int[] quantities
    ) => quantities.Select(q => new ActiveAllocation(resourceId, q, interval)).ToArray();

    [Fact]
    public void Evaluate_SharedCapacity_AllowsWhenUnderLimit()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 1, interval);
        var active = Allocations(_resourceId, interval, 1, 1);
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
        result.ConsumedQuantity.Should().Be(2);
        result.EffectiveCapacity.Should().Be(4);
    }

    [Fact]
    public void Evaluate_SharedCapacity_AllowsAtExactBoundary()
    {
        // Test Matrix §3, item 3: sum + requested <= effective is allowed AT the boundary.
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 1, interval);
        var active = Allocations(_resourceId, interval, 1, 1, 1); // consumed = 3
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            OpenAllDay(_resourceId),
            active,
            request
        ); // 3 + 1 == 4

        result.IsAllowed.Should().BeTrue();
        result.ConsumedQuantity.Should().Be(3);
        result.RequestedQuantity.Should().Be(1);
        result.EffectiveCapacity.Should().Be(4);
    }

    [Fact]
    public void Evaluate_SharedCapacity_RejectsOneOverTheBoundary()
    {
        // Same boundary, one unit over: 3 already allocated, 2 requested, limit 4 -> 5 > 4.
        // This is the literal example from the work-package brief.
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 2, interval);
        var active = Allocations(_resourceId, interval, 1, 1, 1); // consumed = 3
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.SharedCapacityExceeded);
        result.ConsumedQuantity.Should().Be(3);
        result.RequestedQuantity.Should().Be(2);
        result.EffectiveCapacity.Should().Be(4);
        result.Explanation.Should().Contain("3").And.Contain("2").And.Contain("4");
    }

    [Fact]
    public void Evaluate_SharedCapacity_OnlySumsAllocationsOverlappingTheRequestedInterval()
    {
        var requestInterval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var nonOverlappingInterval = new TimeInterval(Utc(6, 0), Utc(7, 0));
        var request = new AllocationRequest(_resourceId, 1, requestInterval);
        var active = new[]
        {
            new ActiveAllocation(_resourceId, 4, nonOverlappingInterval), // would exceed the limit if counted
        };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
        result.ConsumedQuantity.Should().Be(0);
    }

    [Fact]
    public void Evaluate_SharedCapacity_OverbookingAllowed_BypassesTheCeiling()
    {
        // OverbookingAllowed is stored but unused before this slice (CapacityPolicy.cs's own
        // doc comment: "Slice B conflict-engine concern"). Interpreted here as: when true, the
        // capacity ceiling never rejects.
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 2, interval);
        var active = Allocations(_resourceId, interval, 1, 1, 1, 1); // consumed = 4, already at the limit
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4, overbookingAllowed: true) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
        result.ConsumedQuantity.Should().Be(4);
        result.RequestedQuantity.Should().Be(2);
    }

    [Fact]
    public void Evaluate_SharedCapacity_WithoutOverbooking_OneOverIsStillRejected()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 1, interval);
        var active = Allocations(_resourceId, interval, 1, 1, 1, 1); // consumed = 4, already at the limit
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4, overbookingAllowed: false) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.SharedCapacityExceeded);
    }

    [Fact]
    public void Evaluate_SharedCapacity_IgnoresAllocationsForOtherResources()
    {
        var otherResourceId = Guid.NewGuid();
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(_resourceId, 1, interval);
        var active = new[] { new ActiveAllocation(otherResourceId, 10, interval) };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            OpenAllDay(_resourceId),
            active,
            request
        );

        result.IsAllowed.Should().BeTrue();
        result.ConsumedQuantity.Should().Be(0);
    }
}
