using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>
/// Guard-clause and defensive-validation tests for the ConflictEngine value types and for
/// ConflictEvaluator.Evaluate's own wiring checks. Structural invariants (non-positive
/// quantities, negative buffers, mismatched resource ids across inputs) throw, matching
/// TimeInterval's own convention; genuine domain outcomes (a missing capacity policy) return a
/// structured ConflictEvaluation instead.
/// </summary>
public sealed class ConflictEngineValidationTests
{
    private readonly Guid _resourceId = Guid.NewGuid();

    [Fact]
    public void AllocationRequest_RejectsNonPositiveQuantity()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var act = () => new AllocationRequest(_resourceId, 0, interval);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AllocationRequest_RejectsNegativeSetupBuffer()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var act = () =>
            new AllocationRequest(_resourceId, 1, interval, bufferBefore: TimeSpan.FromMinutes(-1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AllocationRequest_RejectsNegativeCleanupBuffer()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var act = () =>
            new AllocationRequest(_resourceId, 1, interval, bufferAfter: TimeSpan.FromMinutes(-1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AllocationRequest_EffectiveInterval_AppliesBothBuffers()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));
        var request = new AllocationRequest(
            _resourceId,
            1,
            interval,
            bufferBefore: TimeSpan.FromMinutes(15),
            bufferAfter: TimeSpan.FromMinutes(30)
        );

        request.EffectiveInterval.Should().Be(new TimeInterval(Utc(8, 45), Utc(10, 30)));
    }

    [Fact]
    public void ActiveAllocation_RejectsNonPositiveQuantity()
    {
        var interval = new TimeInterval(Utc(9, 0), Utc(10, 0));

        var act = () => new ActiveAllocation(_resourceId, 0, interval);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ResourceGraph_ForLeaf_AffectedResourceIdsContainsOnlyItself()
    {
        var graph = ResourceGraph.ForLeaf(_resourceId);

        graph.ResourceId.Should().Be(_resourceId);
        graph.AffectedResourceIds.Should().Equal(_resourceId);
    }

    [Fact]
    public void Evaluate_MissingCapacityPolicy_ReturnsAStructuredRejection_NeverThrows()
    {
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );
        var graph = ResourceGraph.ForLeaf(_resourceId);

        var result = ConflictEvaluator.Evaluate(
            graph,
            Array.Empty<CapacityPolicy>(),
            OpenAllDay(_resourceId),
            Array.Empty<ActiveAllocation>(),
            request
        );

        result.IsAllowed.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.CapacityPolicyMissing);
    }

    [Fact]
    public void Evaluate_ThrowsArgumentException_WhenGraphResourceIdDoesNotMatchRequest()
    {
        var mismatchedGraph = ResourceGraph.ForLeaf(Guid.NewGuid());
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );

        var act = () =>
            ConflictEvaluator.Evaluate(
                mismatchedGraph,
                new[] { Exclusive() },
                OpenAllDay(_resourceId),
                Array.Empty<ActiveAllocation>(),
                request
            );

        act.Should().Throw<ArgumentException>().WithParameterName("graph");
    }

    [Fact]
    public void Evaluate_ThrowsArgumentException_WhenAvailabilityResourceIdDoesNotMatchRequest()
    {
        var graph = ResourceGraph.ForLeaf(_resourceId);
        var mismatchedAvailability = OpenAllDay(Guid.NewGuid());
        var request = new AllocationRequest(
            _resourceId,
            1,
            new TimeInterval(Utc(9, 0), Utc(10, 0))
        );

        var act = () =>
            ConflictEvaluator.Evaluate(
                graph,
                new[] { Exclusive() },
                mismatchedAvailability,
                Array.Empty<ActiveAllocation>(),
                request
            );

        act.Should().Throw<ArgumentException>().WithParameterName("availability");
    }
}
