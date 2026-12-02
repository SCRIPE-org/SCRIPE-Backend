using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using static Venue.Domain.Tests.ConflictEngine.ConflictEngineTestFixtures;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>
/// Type-level tests for the <see cref="ConflictEvaluation"/> result shape itself — Test Matrix
/// §3 items 19-20 (retry/stale-version distinction), exercised at the type level since
/// ConflictEvaluator.Evaluate itself never produces a retry outcome (that is a persistence-layer
/// concern applying the compare-and-swap protocol, Decision Register D-24).
/// </summary>
public sealed class ConflictEvaluationTests
{
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly TimeInterval _interval = new(Utc(9, 0), Utc(10, 0));

    [Fact]
    public void Allowed_HasIsAllowedTrue_AndNoReasonCode_AndIsNotRetryable()
    {
        var result = ConflictEvaluation.Allowed(_resourceId, _interval, "free");

        result.IsAllowed.Should().BeTrue();
        result.IsRetryable.Should().BeFalse();
        result.ReasonCode.Should().BeNull();
    }

    [Fact]
    public void Rejected_HasIsAllowedFalse_AndReasonCodeSet_AndIsNotRetryable()
    {
        var result = ConflictEvaluation.Rejected(
            _resourceId,
            _interval,
            ConflictReasonCode.ExclusiveOverlap,
            "occupied"
        );

        result.IsAllowed.Should().BeFalse();
        result.IsRetryable.Should().BeFalse();
        result.ReasonCode.Should().Be(ConflictReasonCode.ExclusiveOverlap);
    }

    [Fact]
    public void RetryRequired_IsDistinctFromAHardRejection()
    {
        // The retry-vs-hard-reject distinction: "this needs retry" (a persistence-layer CAS
        // outcome) must never be confused with "this is genuinely not allowed".
        var retry = ConflictEvaluation.RetryRequired(
            _resourceId,
            _interval,
            "stale version, retry"
        );
        var hardRejection = ConflictEvaluation.Rejected(
            _resourceId,
            _interval,
            ConflictReasonCode.ExclusiveOverlap,
            "occupied"
        );

        retry.IsAllowed.Should().BeFalse();
        retry.IsRetryable.Should().BeTrue();
        retry.ReasonCode.Should().Be(ConflictReasonCode.ConcurrencyRetryRequired);

        hardRejection.IsAllowed.Should().BeFalse();
        hardRejection.IsRetryable.Should().BeFalse();
    }

    [Fact]
    public void RetryRequired_CarriesTheRemediationGuidanceMessage()
    {
        // Matches the "stale version returns current version + remediation guidance" requirement
        // at the type level - Evaluate itself has no concept of ResourceCapacityBucket.Version,
        // so this is exercised as a capability of the result type, not a behaviour of Evaluate.
        var result = ConflictEvaluation.RetryRequired(
            _resourceId,
            _interval,
            "current version 7 - retry with fresh state"
        );

        result.Explanation.Should().Be("current version 7 - retry with fresh state");
    }

    [Fact]
    public void Allowed_And_Rejected_CarryTheResourceIdAndEffectiveInterval()
    {
        var allowed = ConflictEvaluation.Allowed(_resourceId, _interval, "free");
        var rejected = ConflictEvaluation.Rejected(
            _resourceId,
            _interval,
            ConflictReasonCode.AvailabilityNotOpen,
            "closed"
        );

        allowed.ResourceId.Should().Be(_resourceId);
        allowed.EffectiveInterval.Should().Be(_interval);
        rejected.ResourceId.Should().Be(_resourceId);
        rejected.EffectiveInterval.Should().Be(_interval);
    }
}
