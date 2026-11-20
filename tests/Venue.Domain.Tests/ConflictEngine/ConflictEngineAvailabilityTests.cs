using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>
/// Availability dimension — Test Matrix §3 items 11-12. ConflictEvaluator never resolves
/// precedence itself (calendar → exception → blackout → maintenance is a sibling agent's
/// responsibility); these tests prove it correctly and exclusively consumes whatever the
/// resolved <see cref="AvailabilityProjection"/> says, with no override path.
/// </summary>
public sealed class ConflictEngineAvailabilityTests
{
    private readonly Guid _resourceId = Guid.NewGuid();

    [Fact]
    public void Evaluate_Availability_AllowsWhenRequestFullyWithinASingleOpenInterval()
    {
        var availability = new AvailabilityProjection(
            _resourceId,
            new[] { new TimeInterval(Utc(8, 0), Utc(20, 0)) }
        );
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Availability_ExactBoundaryMatch_IsAllowed()
    {
        var window = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var availability = new AvailabilityProjection(_resourceId, new[] { window });
        var request = new AllocationRequest(_resourceId, 1, window);
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Availability_RejectsWhenRequestFallsOutsideAllOpenIntervals()
    {
        var availability = new AvailabilityProjection(
            _resourceId,
            new[] { new TimeInterval(Utc(8, 0), Utc(9, 0)) }
        );
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }

    [Fact]
    public void Evaluate_Availability_RejectsWhenNoOpenIntervalsAtAll()
    {
        var availability = AvailabilityProjection.Closed(_resourceId);
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }

    [Fact]
    public void Evaluate_Availability_MergesTouchingOpenWindows_AllowsSpanningRequest()
    {
        // Touching AVAILABILITY windows merge into one continuous span - deliberately the
        // opposite rule from touching ALLOCATIONS, which do not conflict. A venue open
        // [09:00,12:00) and [12:00,17:00) is open through 12:00 with no gap.
        var availability = new AvailabilityProjection(
            _resourceId,
            new[]
            {
                new TimeInterval(Utc(9, 0), Utc(12, 0)),
                new TimeInterval(Utc(12, 0), Utc(17, 0)),
            }
        );
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(11, 0), Utc(13, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_Availability_RejectsWhenARealGapExistsBetweenOpenWindows()
    {
        var availability = new AvailabilityProjection(
            _resourceId,
            new[]
            {
                new TimeInterval(Utc(9, 0), Utc(12, 0)),
                new TimeInterval(Utc(13, 0), Utc(17, 0)), // real one-hour gap
            }
        );
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(11, 0), Utc(13, 30))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }

    [Fact]
    public void Evaluate_Availability_HardBlockNotOverridable_WhenResolvedProjectionExcludesIt()
    {
        // Test Matrix §3, item 11 ("Blackout with HardBlock cannot be overridden by an opening
        // exception"). ConflictEvaluator never sees the raw Blackout/Exception rows - only the
        // already-resolved projection. This simulates the sibling precedence-resolution function
        // having already refused to reopen a HardBlock=true blackout despite an availability
        // exception nominally trying to: the 14:00-15:00 maintenance slot simply has no open
        // interval, however that was decided upstream, and there is no parameter anywhere on
        // Evaluate that could let a caller reopen it.
        var availability = new AvailabilityProjection(
            _resourceId,
            new[]
            {
                new TimeInterval(Utc(8, 0), Utc(14, 0)),
                new TimeInterval(Utc(15, 0), Utc(20, 0)),
            }
        );
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(13, 30), Utc(14, 30))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { Exclusive() },
            availability,
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }

    [Fact]
    public void Evaluate_Availability_OutcomeIsDrivenSolelyByTheResolvedProjection()
    {
        // Test Matrix §3, item 12 ("availability precedence order is respected"). Precedence
        // RESOLUTION belongs to a sibling agent; what this proves is that ConflictEvaluator's
        // own outcome is entirely a function of whichever AvailabilityProjection it is handed -
        // there is no independent precedence logic inside this engine. Same
        // request/policy/graph/active state; only the projection differs.
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);
        var policies = new[] { Exclusive() };
        var active = Array.Empty<ActiveAllocation>();

        var whenExceptionWon = new AvailabilityProjection(
            _resourceId,
            new[] { new TimeInterval(Utc(8, 0), Utc(20, 0)) }
        );
        var whenBlackoutWon = AvailabilityProjection.Closed(_resourceId);

        var allowedResult = ConflictEvaluator.Evaluate(
            graph,
            policies,
            whenExceptionWon,
            active,
            request
        );
        var rejectedResult = ConflictEvaluator.Evaluate(
            graph,
            policies,
            whenBlackoutWon,
            active,
            request
        );

        allowedResult.IsAllowed.Should().BeTrue();
        rejectedResult.IsAllowed.Should().BeFalse();
        rejectedResult.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }

    [Fact]
    public void Evaluate_Availability_IsCheckedBeforeCapacity_WhenBothWouldFail()
    {
        // When a request would fail BOTH availability and capacity, availability is reported:
        // there is no point naming a capacity shortfall for a slot the resource is not even
        // open during.
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var availability = AvailabilityProjection.Closed(_resourceId); // fails availability
        var request = new AllocationRequest(_resourceId, 5, interval); // would also fail capacity
        var active = new[] { new ActiveAllocation(_resourceId, 4, interval) };
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            new[] { SharedCapacity(4) },
            availability,
            active,
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.AvailabilityNotOpen);
    }
}
